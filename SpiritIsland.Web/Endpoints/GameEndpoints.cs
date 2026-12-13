using SpiritIsland.Web.Oracle;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Endpoints;

/// <summary> The HTTP layer: JSON in and out and status codes. Nothing about the game itself lives here. </summary>
public static class GameEndpoints {

	public static void MapGameEndpoints( this IEndpointRouteBuilder app ) {
		RouteGroupBuilder api = app.MapGroup( "/api" );

		// The Produces<> lines are what the generated openapi.json (and so the client's TypeScript types) are built from.

		api.MapGet( "/options", () => new SetupOptions( GameSetup.Spirits, GameSetup.Boards, GameSetup.Adversaries, GameSetup.Aspects, GameSetup.AspectConflicts, GameSetup.AdversaryInfo ) )
			.WithName( "getSetupOptions" )
			.Produces<SetupOptions>();

		api.MapGet( "/games", ( IGameFiles files ) => files.List() )
			.WithName( "listGames" )
			.Produces<IReadOnlyList<GameSummary>>();

		api.MapPost( "/games", async ( NewGameRequest request, OracleService oracle ) => {
			try { return Results.Ok( await oracle.CreateAsync( request ) ); }
			catch( ArgumentException ex ) { return Results.BadRequest( new ErrorView( ex.Message ) ); }
		} )
			.WithName( "createGame" )
			.Produces<OracleResponse>()
			.Produces<ErrorView>( StatusCodes.Status400BadRequest );

		// picks: [] just reads the current decision
		api.MapGet( "/games/{id}/static", async ( string id, OracleService oracle )
			=> await oracle.StaticAsync( id ) is { } view ? Results.Ok( view ) : Results.NotFound( new ErrorView( $"No game '{id}'." ) ) )
			.WithName( "getStaticView" )
			.Produces<StaticView>()
			.Produces<ErrorView>( StatusCodes.Status404NotFound );

		api.MapPost( "/games/{id}/decide", async ( string id, DecideRequest request, OracleService oracle )
			=> await oracle.DecideAsync( id, request ) switch {
				DecideOutcome.Ok ok => Results.Ok( ok.Response ),
				DecideOutcome.Stale stale => Results.Conflict( stale.Current ),
				DecideOutcome.BadPick bad => Results.BadRequest( new ErrorView( bad.Message ) ),
				_ => Results.NotFound( new ErrorView( $"No game '{id}'." ) ),
			} )
			.WithName( "decide" )
			.Produces<OracleResponse>()
			.Produces<OracleResponse>( StatusCodes.Status409Conflict ) // stale checkpoint: the body is where the game really is
			.Produces<ErrorView>( StatusCodes.Status400BadRequest )
			.Produces<ErrorView>( StatusCodes.Status404NotFound );

		// back to the start of the previous action (solo games)
		api.MapPost( "/games/{id}/rewind", async ( string id, RewindRequest request, OracleService oracle )
			=> await oracle.RewindAsync( id, request.CheckpointVersion ) switch {
				DecideOutcome.Ok ok => Results.Ok( ok.Response ),
				DecideOutcome.Stale stale => Results.Conflict( stale.Current ),
				DecideOutcome.BadPick bad => Results.BadRequest( new ErrorView( bad.Message ) ),
				_ => Results.NotFound( new ErrorView( $"No game '{id}'." ) ),
			} )
			.WithName( "rewind" )
			.Produces<OracleResponse>()
			.Produces<OracleResponse>( StatusCodes.Status409Conflict )
			.Produces<ErrorView>( StatusCodes.Status400BadRequest )
			.Produces<ErrorView>( StatusCodes.Status404NotFound );
	}
}
