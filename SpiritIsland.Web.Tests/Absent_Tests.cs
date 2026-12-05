using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SpiritIsland.Basegame;
using SpiritIsland.Web.Endpoints;
using SpiritIsland.Web.Multi;

namespace SpiritIsland.Web.Tests;

/// <summary>
/// Absent players (docs/web-multi-player/plan.md): a player can hand their own seat over at any time, another seat can hand it over once that player
/// has been away for the set time (never while the player is connected), and whoever has the claim link takes the seat with the game as the old
/// player left it. There is no skipping.
/// </summary>
public class Absent_Tests( GamesFactory factory ) : IClassFixture<GamesFactory> {

	readonly HttpClient _http = factory.CreateClient();
	SeatPresence Presence => factory.Services.GetRequiredService<SeatPresence>();

	HttpRequestMessage Request( HttpMethod method, string url, string? token, object? body = null ) {
		var request = new HttpRequestMessage( method, url );
		if( token is not null ) request.Headers.Add( LobbyEndpoints.SeatTokenHeader, token );
		if( body is not null ) request.Content = JsonContent.Create( body );
		return request;
	}

	async Task<T> CallAsync<T>( HttpMethod method, string url, string? token, object? body = null ) {
		HttpResponseMessage response = await _http.SendAsync( Request( method, url, token, body ) );
		response.StatusCode.ShouldBe( HttpStatusCode.OK, await response.Content.ReadAsStringAsync() );
		return ( await response.Content.ReadFromJsonAsync<T>() )!;
	}

	Task<HttpResponseMessage> SendAsync( HttpMethod method, string url, string? token, object? body = null ) => _http.SendAsync( Request( method, url, token, body ) );

	/// <summary> A started table of River Surges (seat 0) and Vital Strength (seat 1), with the clock under the test's control. </summary>
	async Task<(string Id, string[] Tokens, Clock Clock)> StartedTableAsync( TimeSpan? absentAfter = null ) {
		var clock = new Clock();
		Presence.Clock = () => clock.Now;
		Presence.AbsentAfter = absentAfter ?? TimeSpan.FromMinutes( 5 );
		var created = await CallAsync<CreatedLobbyView>( HttpMethod.Post, "/api/lobbies", null, new CreateLobbyRequest( "Ann", new LobbySettings( Seats: 2, Seed: 5 ) ) );
		string id = created.Lobby.Id;
		var bo = await CallAsync<JoinedView>( HttpMethod.Post, $"/api/lobbies/{id}/join", null, new JoinLobbyRequest( "Bo" ) );
		await CallAsync<LobbyView>( HttpMethod.Put, $"/api/lobbies/{id}/spirit", created.Token, new ChooseSpiritRequest( RiverSurges.Name ) );
		await CallAsync<LobbyView>( HttpMethod.Put, $"/api/lobbies/{id}/spirit", bo.Token, new ChooseSpiritRequest( VitalStrength.Name ) );
		await CallAsync<LobbyView>( HttpMethod.Put, $"/api/lobbies/{id}/board", created.Token, new ChooseBoardRequest( "A" ) );
		await CallAsync<LobbyView>( HttpMethod.Put, $"/api/lobbies/{id}/board", bo.Token, new ChooseBoardRequest( "B" ) );
		await CallAsync<StartedView>( HttpMethod.Post, $"/api/lobbies/{id}/start", created.Token );
		return (id, [created.Token, bo.Token], clock);
	}

	sealed class Clock {
		public DateTimeOffset Now { get; set; } = new DateTimeOffset( 2026, 1, 1, 12, 0, 0, TimeSpan.Zero );
		public void Pass( TimeSpan time ) => Now += time;
	}

	Task<TableView> ViewAsync( string id, string token ) => CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", token );
	Task<HandOverView> HandOverAsync( string id, string token, int seat ) => CallAsync<HandOverView>( HttpMethod.Post, $"/api/tables/{id}/handover", token, new HandOverRequest( seat ) );

	/// <summary> The seat takes the first action of its menu, answering its own decisions with the first option. </summary>
	async Task ActAsync( string id, string token ) {
		TableView view = await ViewAsync( id, token );
		view.Menu.Actions.ShouldNotBeEmpty();
		var picks = new List<string>();
		for( int attempt = 0; attempt < 30; ++attempt ) {
			SubmitView done = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", token, new SubmitRequest( view.Version, view.Menu.Actions[0], [.. picks] ) );
			if( done.Outcome != "Incomplete" ) return;
			picks.Add( done.Next!.Decision.Options[0].Id );
		}
	}

	[Fact]
	public async Task APlayerWhoLeaves_HandsTheSeatOver_AndTheNewPlayerGetsTheGameAsItWas() {
		(string id, string[] tokens, _) = await StartedTableAsync();
		TableView before = await ViewAsync( id, tokens[0] );
		string[] hand = [.. before.Game.Spirits[0].Hand.Select( c => c.Name )];
		hand.ShouldNotBeEmpty();

		HandOverView handedOver = await HandOverAsync( id, tokens[0], 0 );

		// the old token no longer works, and the table sees a vacant seat
		( await SendAsync( HttpMethod.Get, $"/api/tables/{id}", tokens[0] ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		TableView seenByBo = await ViewAsync( id, tokens[1] );
		seenByBo.Seats[0].Vacant.ShouldBeTrue();
		seenByBo.Seats[0].Name.ShouldBe( "(vacant)" );
		seenByBo.Seats[0].Spirit.ShouldBe( RiverSurges.Name ); // the seat keeps its spirit
		seenByBo.Seats[1].Vacant.ShouldBeFalse();

		// a wrong code does not work; the right one gives the seat, with its hand and everything else
		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/claim", null, new ClaimRequest( "wrong", "Cy" ) ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		JoinedView claimed = await CallAsync<JoinedView>( HttpMethod.Post, $"/api/tables/{id}/claim", null, new ClaimRequest( handedOver.ClaimCode, "Cy" ) );
		claimed.Seat.ShouldBe( 0 );
		claimed.Token.ShouldNotBeNullOrEmpty();
		claimed.Token.ShouldNotBe( tokens[0] );

		TableView seenByCy = await ViewAsync( id, claimed.Token );
		seenByCy.YourSeat.ShouldBe( 0 );
		seenByCy.Seats[0].Name.ShouldBe( "Cy" );
		seenByCy.Seats[0].Vacant.ShouldBeFalse();
		seenByCy.Game.Spirits[0].Hand.Select( c => c.Name ).ShouldBe( hand );
		seenByCy.Version.ShouldBeGreaterThanOrEqualTo( before.Version );

		// the link works once
		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/claim", null, new ClaimRequest( handedOver.ClaimCode, "Dee" ) ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
	}

	[Fact]
	public async Task TheNewPlayer_CanPlayOn_AndTheGameDoesNotNoticeTheChange() {
		(string id, string[] tokens, _) = await StartedTableAsync();
		await ViewAsync( id, tokens[0] ); // (River has no starting action: Ann is done with the first step)
		await ActAsync( id, tokens[1] ); // Bo places his starting presence: the table is at Growth
		HandOverView handedOver = await HandOverAsync( id, tokens[0], 0 );
		JoinedView claimed = await CallAsync<JoinedView>( HttpMethod.Post, $"/api/tables/{id}/claim", null, new ClaimRequest( handedOver.ClaimCode, "Cy" ) );

		TableView table = await ViewAsync( id, claimed.Token );
		table.Menu.Actions.ShouldNotBeEmpty();
		SubmitView done = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", claimed.Token, new SubmitRequest( table.Version, table.Menu.Actions[0], [] ) );

		done.Outcome.ShouldBeOneOf( "Accepted", "Incomplete" ); // the new player acts as the old one could
	}

	[Fact]
	public async Task AnotherSeat_CannotHandOverAPresentPlayersSeat_UntilThePlayerHasBeenAwayForTheSetTime() {
		(string id, string[] tokens, Clock clock) = await StartedTableAsync( TimeSpan.FromMinutes( 5 ) );
		await ViewAsync( id, tokens[0] ); // Ann is here

		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/handover", tokens[1], new HandOverRequest( 0 ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );

		clock.Pass( TimeSpan.FromMinutes( 4 ) );
		await ViewAsync( id, tokens[1] ); // (Bo keeps looking; Ann does not)
		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/handover", tokens[1], new HandOverRequest( 0 ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );

		clock.Pass( TimeSpan.FromMinutes( 2 ) ); // 6 minutes without a sign of Ann
		HandOverView handedOver = await HandOverAsync( id, tokens[1], 0 );

		handedOver.ClaimCode.ShouldNotBeNullOrEmpty();
		( await ViewAsync( id, tokens[1] ) ).Seats[0].Vacant.ShouldBeTrue();
		( await SendAsync( HttpMethod.Get, $"/api/tables/{id}", tokens[0] ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden ); // Ann's token is dead
	}

	[Fact]
	public async Task APlayerWhoIsConnected_IsNeverAbsent_HoweverLongTheyAreQuiet() {
		(string id, string[] tokens, Clock clock) = await StartedTableAsync( TimeSpan.FromMinutes( 5 ) );
		Presence.Connect( id, 0 ); // Ann has the table open (an event stream)

		clock.Pass( TimeSpan.FromHours( 2 ) );
		await ViewAsync( id, tokens[1] );

		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/handover", tokens[1], new HandOverRequest( 0 ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
		TableView table = await ViewAsync( id, tokens[1] );
		table.Seats[0].Present.ShouldBeTrue();
		table.Seats[0].AwaySeconds.ShouldBe( 0 );

		Presence.Disconnect( id, 0 ); // she closes the tab: the time starts then
		clock.Pass( TimeSpan.FromMinutes( 3 ) );
		( await ViewAsync( id, tokens[1] ) ).Seats[0].AwaySeconds.ShouldBe( 180 );
		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/handover", tokens[1], new HandOverRequest( 0 ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
		clock.Pass( TimeSpan.FromMinutes( 3 ) );
		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/handover", tokens[1], new HandOverRequest( 0 ) ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
	}

	[Fact]
	public async Task TheView_SaysWhoIsAwayAndHowLong_AndWhenTheTableMayHandTheSeatOver() {
		(string id, string[] tokens, Clock clock) = await StartedTableAsync( TimeSpan.FromMinutes( 7 ) );
		await ViewAsync( id, tokens[0] );
		clock.Pass( TimeSpan.FromSeconds( 90 ) );

		TableView table = await ViewAsync( id, tokens[1] );

		table.AbsentAfterSeconds.ShouldBe( 420 );
		table.Seats[0].AwaySeconds.ShouldBe( 90 );
		table.Seats[0].Present.ShouldBeFalse();
		table.Seats[1].AwaySeconds.ShouldBe( 0 ); // the one who is looking is here
	}

	[Fact]
	public async Task AVacantSeat_CanBeHandedOverAgain_AndTheOldLinkStopsWorking()
	{
		(string id, string[] tokens, _) = await StartedTableAsync();
		HandOverView first = await HandOverAsync( id, tokens[0], 0 );

		HandOverView again = await HandOverAsync( id, tokens[1], 0 ); // any seat can ask for a fresh link for a vacant seat

		again.ClaimCode.ShouldNotBe( first.ClaimCode );
		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/claim", null, new ClaimRequest( first.ClaimCode, "Cy" ) ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/claim", null, new ClaimRequest( again.ClaimCode, "Cy" ) ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
	}

	[Fact]
	public async Task AClaimNeedsAName_AndAHandoverNeedsARealSeat() {
		(string id, string[] tokens, _) = await StartedTableAsync();
		HandOverView handedOver = await HandOverAsync( id, tokens[0], 0 );

		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/claim", null, new ClaimRequest( handedOver.ClaimCode, "  " ) ) ).StatusCode.ShouldBe( HttpStatusCode.BadRequest );
		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/handover", tokens[1], new HandOverRequest( 7 ) ) ).StatusCode.ShouldBe( HttpStatusCode.BadRequest );
		( await SendAsync( HttpMethod.Post, $"/api/tables/{id}/handover", "not-a-token", new HandOverRequest( 0 ) ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		( await SendAsync( HttpMethod.Post, "/api/tables/nosuchgame/claim", null, new ClaimRequest( "x", "Cy" ) ) ).StatusCode.ShouldBe( HttpStatusCode.NotFound );
	}

	[Fact]
	public async Task WatchersOfTheTable_AreToldWhenASeatIsHandedOverAndClaimed() {
		(string id, string[] tokens, _) = await StartedTableAsync();
		ChangeHub hub = factory.Services.GetRequiredService<ChangeHub>();
		using ChangeHub.Subscription watch = hub.Watch( id );
		long start = await watch.Reader.ReadAsync(); // (told on arrival)

		HandOverView handedOver = await HandOverAsync( id, tokens[0], 0 );
		long afterHandOver = await watch.Reader.ReadAsync().AsTask().WaitAsync( TimeSpan.FromSeconds( 5 ) );
		await CallAsync<JoinedView>( HttpMethod.Post, $"/api/tables/{id}/claim", null, new ClaimRequest( handedOver.ClaimCode, "Cy" ) );
		long afterClaim = await watch.Reader.ReadAsync().AsTask().WaitAsync( TimeSpan.FromSeconds( 5 ) );

		afterHandOver.ShouldBeGreaterThan( start );
		afterClaim.ShouldBeGreaterThan( afterHandOver );
	}

	[Fact]
	public async Task TheTableWaitsForAVacantSeat_NothingIsSkipped() {
		(string id, string[] tokens, _) = await StartedTableAsync();
		await HandOverAsync( id, tokens[0], 0 );

		// Bo takes the actions he has until the step needs Ann's seat: the step does not end without it
		TableView table = await ViewAsync( id, tokens[1] );
		for( int turn = 0; turn < 30 && table.Menu.Actions.Length > 0; ++turn ) {
			string action = table.Menu.Kind is "Fast" or "Slow" ? "Done" : table.Menu.Actions[0];
			var picks = new List<string>();
			for( int attempt = 0; attempt < 30; ++attempt ) {
				SubmitView done = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[1], new SubmitRequest( table.Version, action, [.. picks] ) );
				if( done.Outcome != "Incomplete" ) break;
				picks.Add( done.Next!.Decision.Options[0].Id );
			}
			table = await ViewAsync( id, tokens[1] );
		}

		table.Menu.Kind.ShouldBe( "Waiting" );
		table.Seats[0].Vacant.ShouldBeTrue();
		table.Seats[0].Done.ShouldBeFalse(); // nothing was done for the vacant seat
		table.Step.ShouldNotBe( "Invaders" );
	}
}
