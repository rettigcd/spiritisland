using SpiritIsland.Web.Multi;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Endpoints;

/// <summary> Setting up a multiplayer game: the lobby, joining it, choosing spirits, starting. A seat is identified by its secret token. </summary>
public static class LobbyEndpoints {

	public const string SeatTokenHeader = "X-Seat-Token";

	public static void MapLobbyEndpoints( this IEndpointRouteBuilder app ) {
		RouteGroupBuilder api = app.MapGroup( "/api/lobbies" );

		api.MapPost( "/", ( CreateLobbyRequest request, LobbyService lobbies, HttpContext context ) => Run( async () => {
			(LobbyView view, string token) = await lobbies.CreateAsync( request.Name, request.Settings ?? new LobbySettings() );
			return Results.Ok( new CreatedLobbyView( view, token ) );
		} ) )
			.WithName( "createLobby" )
			.Produces<CreatedLobbyView>()
			.Produces<ErrorView>( StatusCodes.Status400BadRequest );

		api.MapGet( "/{id}", ( string id, LobbyService lobbies, HttpContext context ) => Run( async () => Results.Ok( await lobbies.GetAsync( id, Token( context ) ) ) ) )
			.WithName( "getLobby" )
			.Produces<LobbyView>()
			.Produces<ErrorView>( StatusCodes.Status404NotFound );

		api.MapPost( "/{id}/join", ( string id, JoinLobbyRequest request, LobbyService lobbies ) => Run( async () => Results.Ok( await lobbies.JoinAsync( id, request.Name ) ) ) )
			.WithName( "joinLobby" )
			.Produces<JoinedView>()
			.Produces<ErrorView>( StatusCodes.Status409Conflict );

		api.MapPost( "/{id}/leave", ( string id, LobbyService lobbies, HttpContext context ) => Run( async () => {
			await lobbies.LeaveAsync( id, Token( context ) );
			return Results.NoContent();
		} ) )
			.WithName( "leaveLobby" )
			.Produces( StatusCodes.Status204NoContent );

		api.MapPut( "/{id}/spirit", ( string id, ChooseSpiritRequest request, LobbyService lobbies, HttpContext context )
			=> Run( async () => Results.Ok( await lobbies.ChooseSpiritAsync( id, Token( context ), request ) ) ) )
			.WithName( "chooseSpirit" )
			.Produces<LobbyView>()
			.Produces<ErrorView>( StatusCodes.Status409Conflict );

		// Refused with the free boards when another seat took the board first: the player chooses again.
		api.MapPut( "/{id}/board", ( string id, ChooseBoardRequest request, LobbyService lobbies, HttpContext context )
			=> Run( async () => Results.Ok( await lobbies.ChooseBoardAsync( id, Token( context ), request.Board ) ) ) )
			.WithName( "chooseBoard" )
			.Produces<LobbyView>()
			.Produces<BoardTakenView>( StatusCodes.Status409Conflict );

		api.MapPost( "/{id}/remove", ( string id, RemovePlayerRequest request, LobbyService lobbies, HttpContext context )
			=> Run( async () => Results.Ok( await lobbies.RemovePlayerAsync( id, Token( context ), request.Seat ) ) ) )
			.WithName( "removePlayer" )
			.Produces<LobbyView>()
			.Produces<ErrorView>( StatusCodes.Status403Forbidden )
			.Produces<ErrorView>( StatusCodes.Status409Conflict );

		api.MapPut( "/{id}/settings", ( string id, LobbySettings settings, LobbyService lobbies, HttpContext context )
			=> Run( async () => Results.Ok( await lobbies.ChangeSettingsAsync( id, Token( context ), settings ) ) ) )
			.WithName( "changeLobbySettings" )
			.Produces<LobbyView>()
			.Produces<ErrorView>( StatusCodes.Status403Forbidden );

		api.MapPost( "/{id}/start", ( string id, LobbyService lobbies, HttpContext context )
			=> Run( async () => Results.Ok( await lobbies.StartAsync( id, Token( context ) ) ) ) )
			.WithName( "startLobby" )
			.Produces<StartedView>()
			.Produces<ErrorView>( StatusCodes.Status409Conflict );
	}

	internal static string Token( HttpContext context ) => context.Request.Headers[SeatTokenHeader].ToString();

	/// <summary> A failed lobby call becomes a status code and the same JSON error body as the rest of the API. </summary>
	internal static async Task<IResult> Run( Func<Task<IResult>> call ) {
		try { return await call(); }
		catch( BoardTakenException taken ) {
			return Results.Conflict( new BoardTakenView( taken.Message, taken.FreeBoards ) );
		}
		catch( LobbyException ex ) {
			var error = new ErrorView( ex.Message );
			return ex.Failure switch {
				LobbyFailure.NotFound => Results.NotFound( error ),
				LobbyFailure.Forbidden => Results.Json( error, statusCode: StatusCodes.Status403Forbidden ),
				LobbyFailure.Conflict => Results.Conflict( error ),
				_ => Results.BadRequest( error ),
			};
		}
	}
}
