using System.Net;
using System.Net.Http.Json;
using SpiritIsland.Basegame;
using SpiritIsland.Web.Endpoints;
using SpiritIsland.Web.Multi;

namespace SpiritIsland.Web.Tests;

/// <summary> Steps 4 and 5 of docs/web-multi-player/plan.md: what a seat at a started table sees and does, through HTTP. </summary>
public class Table_Tests( GamesFactory factory ) : IClassFixture<GamesFactory> {

	readonly HttpClient _http = factory.CreateClient();

	HttpRequestMessage Request( HttpMethod method, string url, string? token, object? body = null ) {
		var request = new HttpRequestMessage( method, url );
		if( token is not null ) request.Headers.Add( LobbyEndpoints.SeatTokenHeader, token );
		if( body is not null ) request.Content = JsonContent.Create( body );
		return request;
	}

	/// <summary> A started table of River Surges (seat 0) and Vital Strength (seat 1). </summary>
	async Task<(string Id, string[] Tokens)> StartedTableAsync( int seed = 5 ) {
		var created = ( await ( await _http.PostAsJsonAsync( "/api/lobbies", new CreateLobbyRequest( "Ann", new LobbySettings( Seats: 2, Seed: seed ) ) ) ).Content.ReadFromJsonAsync<CreatedLobbyView>() )!;
		string id = created.Lobby.Id;
		var bo = ( await ( await _http.PostAsJsonAsync( $"/api/lobbies/{id}/join", new JoinLobbyRequest( "Bo" ) ) ).Content.ReadFromJsonAsync<JoinedView>() )!;
		await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/spirit", created.Token, new ChooseSpiritRequest( RiverSurges.Name ) ) );
		await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/spirit", bo.Token, new ChooseSpiritRequest( VitalStrength.Name ) ) );
		( await _http.SendAsync( Request( HttpMethod.Post, $"/api/lobbies/{id}/start", created.Token ) ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		return (id, [created.Token, bo.Token]);
	}

	async Task<T> CallAsync<T>( HttpMethod method, string url, string? token, object? body = null ) {
		HttpResponseMessage response = await _http.SendAsync( Request( method, url, token, body ) );
		response.StatusCode.ShouldBe( HttpStatusCode.OK, await response.Content.ReadAsStringAsync() );
		return ( await response.Content.ReadFromJsonAsync<T>() )!;
	}

	Task<TableView> ViewAsync( string id, string token ) => CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", token );

	/// <summary> What a client does for its seat: take the first action of its menu, answering the decisions of its own with the first option. </summary>
	async Task<string> TurnAsync( string id, string token ) {
		TableView table = await ViewAsync( id, token );
		string[] actions = table.Menu.Actions;
		if( actions.Length == 0 ) return table.Menu.Kind;
		// (Done ends Fast and Slow: the first action of those menus is a power, which a game of first options would repeat forever)
		string action = table.Menu.Kind is "Fast" or "Slow" ? "Done" : actions[0];
		var picks = new List<string>();
		for( int attempt = 0; attempt < 60; ++attempt ) {
			SubmitView result = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", token, new SubmitRequest( table.Version, action, [.. picks] ) );
			if( result.Outcome != "Incomplete" ) return $"{table.Menu.Kind}:{result.Outcome}";
			picks.Add( result.Next!.Decision.Options[0].Id );
		}
		throw new InvalidOperationException( "an action never finished" );
	}

	/// <summary> Plays the Init step (each spirit places its starting presence) so the table is at the start of Growth. </summary>
	async Task ReachGrowthAsync( string id, string[] tokens ) {
		for( int attempt = 0; attempt < 10 && ( await ViewAsync( id, tokens[0] ) ).Step == "Init"; ++attempt )
			foreach( string token in tokens ) await TurnAsync( id, token );
		( await ViewAsync( id, tokens[0] ) ).Step.ShouldBe( "Growth" );
	}

	[Fact]
	public async Task ATableIsOnlyForItsSeats() {
		(string id, string[] tokens) = await StartedTableAsync();

		( await _http.SendAsync( Request( HttpMethod.Get, $"/api/tables/{id}", null ) ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		( await _http.SendAsync( Request( HttpMethod.Get, $"/api/tables/{id}", "not-a-token" ) ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		( await _http.SendAsync( Request( HttpMethod.Get, "/api/tables/nosuchgame", tokens[0] ) ) ).StatusCode.ShouldBe( HttpStatusCode.NotFound );
		( await _http.SendAsync( Request( HttpMethod.Get, $"/api/tables/{id}", tokens[1] ) ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
	}

	[Fact]
	public async Task EachSeat_SeesItsOwnCards_AndNotTheOthers() {
		(string id, string[] tokens) = await StartedTableAsync();

		TableView first = await ViewAsync( id, tokens[0] );
		TableView second = await ViewAsync( id, tokens[1] );

		first.YourSeat.ShouldBe( 0 );
		second.YourSeat.ShouldBe( 1 );
		first.Seats.Select( s => s.Name ).ShouldBe( ["Ann", "Bo"] );
		first.Seats.Select( s => s.Spirit ).ShouldBe( [RiverSurges.Name, VitalStrength.Name] );
		first.Game.ViewerSpiritId.ShouldBe( RiverSurges.Name );
		second.Game.ViewerSpiritId.ShouldBe( VitalStrength.Name );

		first.Game.Spirits[0].Hand.ShouldNotBeEmpty();
		first.Game.Spirits[1].Hand.ShouldBeEmpty(); // Bo's hand is not Ann's to see
		first.Game.Spirits[1].Discard.ShouldBeEmpty();
		second.Game.Spirits[1].Hand.ShouldNotBeEmpty();
		second.Game.Spirits[0].Hand.ShouldBeEmpty();

		first.Game.Spirits[1].Presence.ShouldNotBeNull(); // what is on the table is public
		first.Game.Spaces.Length.ShouldBeGreaterThan( 8 ); // two boards
	}

	[Fact]
	public async Task TheMenu_OfTheFirstStep_NamesTheActionsToSend() {
		(string id, string[] tokens) = await StartedTableAsync();

		TableView start = await ViewAsync( id, tokens[0] );
		start.Step.ShouldBe( "Init" ); // a game begins with each spirit placing its starting presence
		start.Menu.Kind.ShouldBeOneOf( "Init", "Waiting" ); // (a spirit with no starting action waits for the others)
		await ReachGrowthAsync( id, tokens );

		TableView table = await ViewAsync( id, tokens[0] );

		table.Menu.Kind.ShouldBe( "Growth" );
		table.Menu.Actions.ShouldNotBeEmpty();
		table.Menu.Actions.Distinct().Count().ShouldBe( table.Menu.Actions.Length ); // repeated titles are told apart
		table.Version.ShouldBeGreaterThan( 0 );
		table.Result.ShouldBeNull();
	}

	[Fact]
	public async Task StepShowsTheNextDecision_ChangesNothing_AndRefusesAnActionThatIsNotThere() {
		(string id, string[] tokens) = await StartedTableAsync();
		await ReachGrowthAsync( id, tokens );
		TableView before = await ViewAsync( id, tokens[0] );
		string action = before.Menu.Actions.First( a => a.StartsWith( "Place Presence" ) );

		StepView step = await CallAsync<StepView>( HttpMethod.Post, $"/api/tables/{id}/step", tokens[0], new StepRequest( action, [] ) );

		step.Outcome.ShouldBe( "NeedsPick" );
		step.Next!.Yours.ShouldBeTrue();
		step.Next.Decision.Options.ShouldNotBeEmpty();
		( await ViewAsync( id, tokens[0] ) ).Version.ShouldBe( before.Version );

		StepView invalid = await CallAsync<StepView>( HttpMethod.Post, $"/api/tables/{id}/step", tokens[0], new StepRequest( "No Such Action", [] ) );
		invalid.Outcome.ShouldBe( "Invalid" );
		invalid.Why.ShouldNotBeNullOrEmpty();
	}

	[Fact]
	public async Task ASubmittedAction_IsCommitted_AndARejectedOneChangesNothing() {
		(string id, string[] tokens) = await StartedTableAsync();
		await ReachGrowthAsync( id, tokens );
		TableView before = await ViewAsync( id, tokens[0] );
		string action = before.Menu.Actions.First( a => a.StartsWith( "Place Presence" ) );

		SubmitView rejected = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( before.Version, action, ["No Such Land"] ) );
		rejected.Outcome.ShouldBe( "Rejected" );
		rejected.BadPick.ShouldBe( 0 );
		rejected.Table.Version.ShouldBe( before.Version );

		SubmitView incomplete = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( before.Version, action, [] ) );
		incomplete.Outcome.ShouldBe( "Incomplete" );
		string land = incomplete.Next!.Decision.Options[0].Id;

		SubmitView accepted = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( before.Version, action, [land] ) );
		accepted.Outcome.ShouldBe( "Accepted" );
		accepted.Table.Version.ShouldBeGreaterThan( before.Version );
		( await ViewAsync( id, tokens[1] ) ).Version.ShouldBe( accepted.Table.Version ); // the other seat sees the same game
	}

	[Fact]
	public async Task ASeatCannotAnswerAQuestionThatIsNotForIt() {
		(string id, string[] tokens) = await StartedTableAsync();

		HttpResponseMessage response = await _http.SendAsync( Request( HttpMethod.Post, $"/api/tables/{id}/answer", tokens[0], new AnswerRequest( 99, "x" ) ) );

		response.StatusCode.ShouldBe( HttpStatusCode.Conflict );
	}

	[Fact]
	public async Task TwoSeats_TakingTurns_PlayThroughTheFirstRound() {
		(string id, string[] tokens) = await StartedTableAsync();
		int version = 0;

		for( int turn = 0; turn < 40; ++turn ) {
			await TurnAsync( id, tokens[turn % 2] );
			TableView table = await ViewAsync( id, tokens[turn % 2] );
			table.Version.ShouldBeGreaterThanOrEqualTo( version );
			version = table.Version;
			// whoever looks, the other spirit's cards stay hidden
			table.Game.Spirits[1 - table.YourSeat].Hand.ShouldBeEmpty();
		}

		version.ShouldBeGreaterThan( 10 );
		( await ViewAsync( id, tokens[0] ) ).Step.ShouldNotBe( "Growth" ); // past Growth
	}
}
