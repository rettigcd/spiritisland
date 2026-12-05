using System.Text;
using SpiritIsland.Web.Multi;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Endpoints;

/// <summary>
/// Server-sent events (docs/web-multi-player/plan.md, step 6): a stream that says "this lobby or table changed". It carries a revision number and
/// nothing else; the client then asks for its own view. A comment line is sent every few seconds so a proxy does not close an idle stream.
/// The browser's <c>EventSource</c> cannot send the seat's token header, so the client reads the stream with <c>fetch</c>.
/// </summary>
public static class EventEndpoints {

	/// <summary> How long a stream may be quiet before a keep-alive line is sent. A test shortens it. </summary>
	public static TimeSpan KeepAlive { get; set; } = TimeSpan.FromSeconds( 15 );

	public static void MapEventEndpoints( this IEndpointRouteBuilder app ) {
		// A lobby holds no secrets (no tokens, no cards), so anybody who knows its id may watch it.
		app.MapGet( "/api/lobbies/{id}/events", ( string id, ChangeHub hub, ILobbyFiles lobbies, HttpContext context ) =>
			lobbies.Read( id ) is null ? Task.FromResult( Results.NotFound( new ErrorView( $"No game '{id}'." ) ) ) : Stream( id, hub, context ) )
			.WithName( "watchLobby" )
			.Produces( StatusCodes.Status200OK, contentType: "text/event-stream" )
			.Produces<ErrorView>( StatusCodes.Status404NotFound );

		app.MapGet( "/api/tables/{id}/events", async ( string id, ChangeHub hub, MultiGameHost games, SeatPresence presence, HttpContext context ) => {
			MultiGameRecord? record = games.Find( id );
			if( record is null ) return Results.NotFound( new ErrorView( $"No game '{id}'." ) );
			string token = LobbyEndpoints.Token( context );
			int seat = string.IsNullOrEmpty( token ) ? -1 : Array.FindIndex( record.Seats, s => s.Token == token );
			if( seat < 0 )
				return Results.Json( new ErrorView( "That token does not belong to a seat at this table." ), statusCode: StatusCodes.Status403Forbidden );
			// while the stream is open the seat is present; the others are told when it comes or goes (they ask for their view again)
			presence.Connect( id, seat );
			hub.Publish( id );
			try { return await Stream( id, hub, context ); }
			finally { presence.Disconnect( id, seat ); hub.Publish( id ); }
		} )
			.WithName( "watchTable" )
			.Produces( StatusCodes.Status200OK, contentType: "text/event-stream" )
			.Produces<ErrorView>( StatusCodes.Status403Forbidden );
	}

	static async Task<IResult> Stream( string id, ChangeHub hub, HttpContext context ) {
		HttpResponse response = context.Response;
		response.Headers.ContentType = "text/event-stream";
		response.Headers.CacheControl = "no-cache";
		response.Headers["X-Accel-Buffering"] = "no"; // (a reverse proxy must not hold the stream back)
		await response.Body.FlushAsync( context.RequestAborted );

		// A stream never ends by itself, and a server that is shutting down waits for the requests in progress: so the stream also ends when the server
		// starts to stop (the browser opens it again once the server is back).
		CancellationToken stopping = context.RequestServices.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
		using var ending = CancellationTokenSource.CreateLinkedTokenSource( context.RequestAborted, stopping );
		CancellationToken end = ending.Token;

		using ChangeHub.Subscription watch = hub.Watch( id );
		try {
			while( !end.IsCancellationRequested ) {
				using var wait = CancellationTokenSource.CreateLinkedTokenSource( end );
				wait.CancelAfter( KeepAlive );
				string message;
				try {
					long revision = await watch.Reader.ReadAsync( wait.Token );
					message = $"event: changed\ndata: {{\"revision\":{revision}}}\n\n";
				}
				catch( OperationCanceledException ) when( !end.IsCancellationRequested ) {
					message = ": keep-alive\n\n";
				}
				await response.Body.WriteAsync( Encoding.UTF8.GetBytes( message ), end );
				await response.Body.FlushAsync( end );
			}
		}
		catch( OperationCanceledException ) { /* the client went away, or the server is stopping */ }
		catch( System.Threading.Channels.ChannelClosedException ) { /* stopped */ }
		return Results.Empty;
	}
}
