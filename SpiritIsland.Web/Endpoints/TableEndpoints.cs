using SpiritIsland.Web.Multi;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Endpoints;

/// <summary>
/// Playing at a started table (docs/web-multi-player/plan.md, steps 4 and 5). The table has the id of the lobby it came from, and every call
/// carries the seat's token in <see cref="LobbyEndpoints.SeatTokenHeader"/>.
/// </summary>
public static class TableEndpoints {

	public static void MapTableEndpoints( this IEndpointRouteBuilder app ) {
		RouteGroupBuilder api = app.MapGroup( "/api/tables" );

		api.MapGet( "/{id}", ( string id, TableService tables, HttpContext context )
			=> LobbyEndpoints.Run( async () => Results.Ok( await tables.ViewAsync( id, LobbyEndpoints.Token( context ) ) ) ) )
			.WithName( "getTable" )
			.Produces<TableView>()
			.Produces<ErrorView>( StatusCodes.Status403Forbidden )
			.Produces<ErrorView>( StatusCodes.Status404NotFound );

		api.MapGet( "/{id}/static", ( string id, TableService tables, HttpContext context )
			=> LobbyEndpoints.Run( async () => Results.Ok( await tables.StaticAsync( id, LobbyEndpoints.Token( context ) ) ) ) )
			.WithName( "getTableStatic" )
			.Produces<StaticView>()
			.Produces<ErrorView>( StatusCodes.Status403Forbidden );

		// What the picks so far need next. Nothing is applied.
		api.MapPost( "/{id}/step", ( string id, StepRequest request, TableService tables, HttpContext context )
			=> LobbyEndpoints.Run( async () => Results.Ok( await tables.StepAsync( id, LobbyEndpoints.Token( context ), request ) ) ) )
			.WithName( "stepTable" )
			.Produces<StepView>()
			.Produces<ErrorView>( StatusCodes.Status403Forbidden );

		api.MapPost( "/{id}/submit", ( string id, SubmitRequest request, TableService tables, HttpContext context )
			=> LobbyEndpoints.Run( async () => Results.Ok( await tables.SubmitAsync( id, LobbyEndpoints.Token( context ), request ) ) ) )
			.WithName( "submitTable" )
			.Produces<SubmitView>()
			.Produces<ErrorView>( StatusCodes.Status403Forbidden );

		// A player leaving hands their seat over; another seat can do it once that player has been away for the set time.
		api.MapPost( "/{id}/handover", ( string id, HandOverRequest request, TableService tables, HttpContext context )
			=> LobbyEndpoints.Run( async () => Results.Ok( await tables.HandOverAsync( id, LobbyEndpoints.Token( context ), request.Seat ) ) ) )
			.WithName( "handOverSeat" )
			.Produces<HandOverView>()
			.Produces<ErrorView>( StatusCodes.Status409Conflict );

		// Whoever has the claim link takes the vacant seat (no seat token: the claim code is the secret).
		api.MapPost( "/{id}/claim", ( string id, ClaimRequest request, TableService tables )
			=> LobbyEndpoints.Run( async () => Results.Ok( await tables.ClaimAsync( id, request ) ) ) )
			.WithName( "claimSeat" )
			.Produces<JoinedView>()
			.Produces<ErrorView>( StatusCodes.Status403Forbidden );

		api.MapPost( "/{id}/answer", ( string id, AnswerRequest request, TableService tables, HttpContext context )
			=> LobbyEndpoints.Run( async () => Results.Ok( await tables.AnswerAsync( id, LobbyEndpoints.Token( context ), request ) ) ) )
			.WithName( "answerTable" )
			.Produces<TableView>()
			.Produces<ErrorView>( StatusCodes.Status409Conflict );
	}
}
