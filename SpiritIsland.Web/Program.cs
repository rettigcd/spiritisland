using Microsoft.AspNetCore.Diagnostics;
using SpiritIsland.Web;
using SpiritIsland.Web.Endpoints;
using SpiritIsland.Web.Multi;
using SpiritIsland.Web.Network;
using SpiritIsland.Web.Oracle;
using SpiritIsland.Web.View;

// --lan: let other devices on the local network connect (by default the server answers only this computer). --wan: also ask the router to
// forward the port (UPnP) so it can be reached from the internet. There is only the shared access token, so see ServerOptions.
// Run them as: dotnet run -- --lan
ServerOptions options = ServerOptions.FromArgs( args );
args = options.Rest;

var builder = WebApplication.CreateBuilder( args );
int port = ServerOptions.PortOf( builder.Configuration["urls"] );
if( options.ListenOnNetwork )
	builder.WebHost.UseUrls( $"http://0.0.0.0:{port}" ); // the port that would have been used, on every network interface
if( options.Wan )
	builder.Services.AddHostedService( sp => new WanPortForwarder( port, new MonoNatRouterFinder(), sp.GetRequiredService<ILogger<WanPortForwarder>>(),
		WanSettings.Normal( AccessToken.IsStillTheStartingValue ) ) );

// Games are kept one JSON file each. GamesDir (setting or environment variable) overrides where.
builder.Services.AddSingleton<IGameFiles>( sp => new GameFiles(
	sp.GetRequiredService<IConfiguration>()["GamesDir"] is { Length: > 0 } dir ? dir : Path.Combine( AppContext.BaseDirectory, "games" ) ) );
builder.Services.AddSingleton<OracleService>();
// Multiplayer games are kept apart from the solo ones, one JSON file each, in a "multi" folder beside them.
builder.Services.AddSingleton<IMultiGameFiles>( sp => new MultiGameFiles( Path.Combine(
	sp.GetRequiredService<IConfiguration>()["GamesDir"] is { Length: > 0 } dir ? dir : Path.Combine( AppContext.BaseDirectory, "games" ), "multi" ) ) );
builder.Services.AddSingleton<ChangeHub>();
// how long a seat that is not connected must have been quiet before the table may hand its seat to someone else (setting Tables:AbsentAfterMinutes; the default is 5)
builder.Services.AddSingleton( new SeatPresence {
	AbsentAfter = TimeSpan.FromMinutes( builder.Configuration.GetValue<double?>( "Tables:AbsentAfterMinutes" ) ?? 5 ),
} );
builder.Services.AddSingleton<MultiGameHost>( sp => new MultiGameHost( sp.GetRequiredService<IMultiGameFiles>(), sp.GetRequiredService<ChangeHub>() ) {
	// how long another spirit's action may wait for a spirit before the action's owner may answer for it (setting Tables:PendingTimeoutMinutes; the default is the engine's 2)
	PendingTimeout = builder.Configuration.GetValue<double?>( "Tables:PendingTimeoutMinutes" ) is double minutes ? TimeSpan.FromMinutes( minutes ) : null,
} );
builder.Services.AddSingleton<ILobbyFiles>( sp => new LobbyFiles( Path.Combine(
	sp.GetRequiredService<IConfiguration>()["GamesDir"] is { Length: > 0 } dir ? dir : Path.Combine( AppContext.BaseDirectory, "games" ), "lobbies" ) ) );
builder.Services.AddSingleton<LobbyService>();
builder.Services.AddSingleton<TableService>();
// Numbers are numbers, never strings: this keeps the API description (and the client's generated types) to plain integers and doubles.
builder.Services.ConfigureHttpJsonOptions( o => o.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict );
builder.Services.AddOpenApi();

WebApplication app = builder.Build();

if( options.ListenOnNetwork )
	app.Lifetime.ApplicationStarted.Register( () => {
		foreach( string address in LanAddresses() )
			app.Logger.LogInformation( "On your network, open http://{Address}:{Port}", address, new Uri( app.Urls.First().Replace( "0.0.0.0", "localhost" ) ).Port );
		app.Logger.LogWarning( "{Option}: every device that can reach this computer can use the server. There is only the shared access token.", options.Wan ? "--wan" : "--lan" );
	} );

// Anything unexpected (an engine failure, a bug) is a 500 with the same JSON error body as the rest of the API, so a client can show it.
app.UseExceptionHandler( errors => errors.Run( async context => {
	Exception? failure = context.Features.Get<IExceptionHandlerFeature>()?.Error;
	context.Response.StatusCode = StatusCodes.Status500InternalServerError;
	await context.Response.WriteAsJsonAsync( new ErrorView( failure?.Message ?? "Something went wrong." ) );
} ) );

// The API needs the access token (a header, so it can only be checked on the calls the client makes). The page itself, its scripts and
// pictures are served to anyone: they hold no game data, and they are what lets the client ask for the token.
app.Use( async ( context, next ) => {
	if( context.Request.Path.StartsWithSegments( "/api" ) && !AccessToken.IsValid( context.Request.Headers[AccessToken.HeaderName] ) ) {
		context.Response.StatusCode = StatusCodes.Status401Unauthorized;
		await context.Response.WriteAsJsonAsync( new ErrorView( "A valid access token is required." ) );
		return;
	}
	await next();
} );

app.UseDefaultFiles(); // the built client (client/ builds into wwwroot)
// The page keeps its name from build to build, so the browser has to ask whether it changed (a quick "not modified" when it did not). The scripts
// and styles in /assets are named from their content, so a changed one has a new name and the old ones can be kept for good. The artwork (/img: pictures,
// card art, elements, flags) and the fonts hardly ever change, so they are kept for a year too: a picture that is replaced needs a hard refresh to be seen.
app.UseStaticFiles( new StaticFileOptions {
	OnPrepareResponse = context => context.Context.Response.Headers.CacheControl =
		LongLived( context.Context.Request.Path ) ? "public, max-age=31536000, immutable" : "no-cache",
} );
static bool LongLived( PathString path ) => path.StartsWithSegments( "/assets" ) || path.StartsWithSegments( "/img" );
app.MapGameEndpoints();
app.MapLobbyEndpoints();
app.MapTableEndpoints();
app.MapEventEndpoints();
app.MapOpenApi();
/// <summary> This computer's IPv4 addresses on its running network connections (not loopback), which is what other devices type in. </summary>
static IEnumerable<string> LanAddresses() => System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
	.Where( n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
		&& n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback )
	.SelectMany( n => n.GetIPProperties().UnicastAddresses )
	.Where( a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork )
	.Select( a => a.Address.ToString() );

app.Run();

public partial class Program; // so the tests can host the app
