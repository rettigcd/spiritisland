using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SpiritIsland.Basegame;
using SpiritIsland.Web.Endpoints;
using SpiritIsland.Web.Multi;
using SpiritIsland.Web.Oracle;

namespace SpiritIsland.Web.Tests;

/// <summary> Step 2 of docs/web-multi-player/plan.md: setting up a game before it starts, through HTTP. </summary>
public class Lobby_Tests( GamesFactory factory ) : IClassFixture<GamesFactory> {

	readonly HttpClient _http = factory.CreateClient();

	HttpRequestMessage Request( HttpMethod method, string url, string? token = null, object? body = null ) {
		var request = new HttpRequestMessage( method, url );
		if( token is not null ) request.Headers.Add( LobbyEndpoints.SeatTokenHeader, token );
		if( body is not null ) request.Content = JsonContent.Create( body );
		return request;
	}

	async Task<(CreatedLobbyView Lobby, string Id)> CreateAsync( LobbySettings? settings = null, string name = "Ann" ) {
		HttpResponseMessage response = await _http.PostAsJsonAsync( "/api/lobbies", new CreateLobbyRequest( name, settings ) );
		response.StatusCode.ShouldBe( HttpStatusCode.OK );
		CreatedLobbyView created = ( await response.Content.ReadFromJsonAsync<CreatedLobbyView>() )!;
		return (created, created.Lobby.Id);
	}

	async Task<JoinedView> JoinAsync( string id, string name ) {
		HttpResponseMessage response = await _http.PostAsJsonAsync( $"/api/lobbies/{id}/join", new JoinLobbyRequest( name ) );
		response.StatusCode.ShouldBe( HttpStatusCode.OK );
		return ( await response.Content.ReadFromJsonAsync<JoinedView>() )!;
	}

	async Task<HttpStatusCode> ChooseAsync( string id, string token, string? spirit, string? aspect = null )
		=> ( await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/spirit", token, new ChooseSpiritRequest( spirit, aspect ) ) ) ).StatusCode;

	async Task<LobbyView> GetAsync( string id, string? token = null )
		=> ( await ( await _http.SendAsync( Request( HttpMethod.Get, $"/api/lobbies/{id}", token ) ) ).Content.ReadFromJsonAsync<LobbyView>() )!;

	Task<HttpResponseMessage> StartAsync( string id, string token ) => _http.SendAsync( Request( HttpMethod.Post, $"/api/lobbies/{id}/start", token ) );

	[Fact]
	public async Task ANewLobby_HasTheCreatorInSeatZero_AndFreeSeats() {
		(CreatedLobbyView created, string id) = await CreateAsync( new LobbySettings( Seats: 3 ) );

		created.Token.ShouldNotBeNullOrEmpty();
		created.Lobby.Seats.Select( s => s.Claimed ).ShouldBe( [true, false, false] );
		created.Lobby.Seats[0].Name.ShouldBe( "Ann" );
		created.Lobby.YourSeat.ShouldBe( 0 );
		created.Lobby.Ready.ShouldBeFalse();

		// somebody who looks without a token is nobody, and never sees a token
		LobbyView anonymous = await GetAsync( id );
		anonymous.YourSeat.ShouldBeNull();
		( await _http.GetStringAsync( $"/api/lobbies/{id}" ) ).ShouldNotContain( created.Token );
		( await GetAsync( id, created.Token ) ).YourSeat.ShouldBe( 0 );
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 5 )]
	public async Task ASeatCountOutsideTwoToFour_IsRefused( int seats ) {
		HttpResponseMessage response = await _http.PostAsJsonAsync( "/api/lobbies", new CreateLobbyRequest( "Ann", new LobbySettings( Seats: seats ) ) );

		response.StatusCode.ShouldBe( HttpStatusCode.BadRequest );
	}

	[Fact]
	public async Task Players_TakeTheFreeSeatsInOrder_AndAFullTableIsRefused() {
		(_, string id) = await CreateAsync();

		JoinedView bo = await JoinAsync( id, "Bo" );
		bo.Seat.ShouldBe( 1 );
		bo.Token.ShouldNotBeNullOrEmpty();

		( await _http.PostAsJsonAsync( $"/api/lobbies/{id}/join", new JoinLobbyRequest( "Cy" ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
		( await GetAsync( id ) ).Seats.Select( s => s.Name ).ShouldBe( ["Ann", "Bo"] );
	}

	[Fact]
	public async Task ASpiritCanBeTakenByOnePlayer_AndOnlyTheSeatsOwnerChoosesIt() {
		(CreatedLobbyView ann, string id) = await CreateAsync();
		JoinedView bo = await JoinAsync( id, "Bo" );

		( await ChooseAsync( id, ann.Token, RiverSurges.Name ) ).ShouldBe( HttpStatusCode.OK );
		( await ChooseAsync( id, bo.Token, RiverSurges.Name ) ).ShouldBe( HttpStatusCode.Conflict ); // taken
		( await ChooseAsync( id, bo.Token, "No Such Spirit" ) ).ShouldBe( HttpStatusCode.BadRequest );
		( await ChooseAsync( id, "not-a-token", VitalStrength.Name ) ).ShouldBe( HttpStatusCode.Forbidden );
		( await ChooseAsync( id, bo.Token, VitalStrength.Name ) ).ShouldBe( HttpStatusCode.OK );

		( await GetAsync( id ) ).Seats.Select( s => s.Spirit ).ShouldBe( [RiverSurges.Name, VitalStrength.Name] );
		// changing one's mind frees the spirit for the other player
		( await ChooseAsync( id, ann.Token, null ) ).ShouldBe( HttpStatusCode.OK );
		( await ChooseAsync( id, bo.Token, RiverSurges.Name ) ).ShouldBe( HttpStatusCode.OK );
	}

	[Fact]
	public async Task OnlyTheCreator_ChangesTheSettings_AndNotBelowTheSeatsTaken() {
		(CreatedLobbyView ann, string id) = await CreateAsync();
		JoinedView bo = await JoinAsync( id, "Bo" );

		( await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/settings", bo.Token, new LobbySettings( Seats: 3 ) ) ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );

		( await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/settings", ann.Token, new LobbySettings( Seats: 3 ) ) ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		( await GetAsync( id ) ).Seats.Length.ShouldBe( 3 );

		( await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/settings", ann.Token, new LobbySettings( Seats: 2, Adversary: "No Such Adversary" ) ) ) ).StatusCode.ShouldBe( HttpStatusCode.BadRequest );

		// a free seat can be taken away, a seat with a player cannot
		await JoinAsync( id, "Cy" );
		( await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/settings", ann.Token, new LobbySettings( Seats: 2 ) ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
	}

	[Fact]
	public async Task APlayerCanLeave_ButTheCreatorCannot() {
		(CreatedLobbyView ann, string id) = await CreateAsync();
		JoinedView bo = await JoinAsync( id, "Bo" );

		( await _http.SendAsync( Request( HttpMethod.Post, $"/api/lobbies/{id}/leave", ann.Token ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
		( await _http.SendAsync( Request( HttpMethod.Post, $"/api/lobbies/{id}/leave", bo.Token ) ) ).StatusCode.ShouldBe( HttpStatusCode.NoContent );

		( await GetAsync( id ) ).Seats.Select( s => s.Claimed ).ShouldBe( [true, false] );
		( await JoinAsync( id, "Cy" ) ).Seat.ShouldBe( 1 );
	}

	[Fact]
	public async Task TheGame_StartsOnlyWhenEverySeatIsTakenWithASpirit_AndOnlyByTheCreator() {
		(CreatedLobbyView ann, string id) = await CreateAsync();
		JoinedView bo = await JoinAsync( id, "Bo" );

		( await StartAsync( id, ann.Token ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict ); // no spirits yet
		await ChooseAsync( id, ann.Token, RiverSurges.Name );
		await ChooseAsync( id, bo.Token, Lobby.RandomSpirit );
		( await GetAsync( id ) ).Ready.ShouldBeTrue();

		( await StartAsync( id, bo.Token ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		( await StartAsync( id, ann.Token ) ).StatusCode.ShouldBe( HttpStatusCode.OK );

		// it has begun: no more joining or choosing, and starting twice is refused
		( await GetAsync( id ) ).Started.ShouldBeTrue();
		( await _http.PostAsJsonAsync( $"/api/lobbies/{id}/join", new JoinLobbyRequest( "Cy" ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
		( await ChooseAsync( id, bo.Token, VitalStrength.Name ) ).ShouldBe( HttpStatusCode.Conflict );
		( await StartAsync( id, ann.Token ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
	}

	[Fact]
	public async Task TheStartedGame_HasTheLobbysIdSeatsAndSettings() {
		(CreatedLobbyView ann, string id) = await CreateAsync( new LobbySettings( Seats: 3, Adversary: "Brandenburg-Prussia", AdversaryLevel: 1, Seed: 42, CommandTheBeasts: true ) );
		JoinedView bo = await JoinAsync( id, "Bo" );
		JoinedView cy = await JoinAsync( id, "Cy" );
		await ChooseAsync( id, ann.Token, RiverSurges.Name );
		await ChooseAsync( id, bo.Token, Lobby.RandomSpirit );
		await ChooseAsync( id, cy.Token, Lobby.RandomSpirit );

		( await StartAsync( id, ann.Token ) ).StatusCode.ShouldBe( HttpStatusCode.OK );

		MultiGameRecord game = factory.Services.GetRequiredService<MultiGameHost>().Find( id )!;
		game.Seats.Select( s => s.Name ).ShouldBe( ["Ann", "Bo", "Cy"] );
		game.Seats.Select( s => s.Token ).ShouldBe( [ann.Token, bo.Token, cy.Token] ); // the same tokens now sit at the game
		game.Config.Boards.ShouldBe( ["A", "B", "C"] );
		game.Config.ShuffleNumber.ShouldBe( 42 );
		game.Config.CommandTheBeasts.ShouldBeTrue();
		game.Config.Adversary!.Name.ShouldBe( "Brandenburg-Prussia" );
		game.Config.Spirits![0].ShouldBe( RiverSurges.Name );
		game.Config.Spirits.Distinct().Count().ShouldBe( 3 ); // the random choices did not repeat a spirit
	}

	async Task<HttpStatusCode> SetAsync( string id, string token, LobbySettings settings )
		=> ( await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/settings", token, settings ) ) ).StatusCode;

	async Task<MultiGameRecord> StartWithAsync( LobbySettings settings ) {
		(CreatedLobbyView ann, string id) = await CreateAsync( settings );
		JoinedView bo = await JoinAsync( id, "Bo" );
		await ChooseAsync( id, ann.Token, RiverSurges.Name );
		await ChooseAsync( id, bo.Token, VitalStrength.Name );
		( await StartAsync( id, ann.Token ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		return factory.Services.GetRequiredService<MultiGameHost>().Find( id )!;
	}

	[Fact]
	public async Task TheCreator_ChoosesTheBoardOfEachSeat() {
		MultiGameRecord game = await StartWithAsync( new LobbySettings( Seats: 2, Boards: ["C", "A"] ) );

		game.Config.Boards.ShouldBe( ["C", "A"] );
	}

	[Fact]
	public async Task RandomBoards_AreDrawnWhenTheGameStarts_ThePlayersGetDifferentOnes_AndTheSameSeedDrawsTheSame() {
		MultiGameRecord first = await StartWithAsync( new LobbySettings( Seats: 2, Seed: 7, RandomBoards: true ) );
		MultiGameRecord again = await StartWithAsync( new LobbySettings( Seats: 2, Seed: 7, RandomBoards: true ) );

		first.Config.Boards!.Length.ShouldBe( 2 );
		first.Config.Boards.Distinct().Count().ShouldBe( 2 );
		first.Config.Boards.ShouldAllBe( board => GameSetup.Boards.Contains( board ) );
		again.Config.Boards.ShouldBe( first.Config.Boards );
	}

	[Fact]
	public async Task ABoardChoice_MustFit_TheSeats_AndBeRealBoardsUsedOnce() {
		(CreatedLobbyView ann, string id) = await CreateAsync();

		( await SetAsync( id, ann.Token, new LobbySettings( Seats: 2, Boards: ["A", "A"] ) ) ).ShouldBe( HttpStatusCode.BadRequest );
		( await SetAsync( id, ann.Token, new LobbySettings( Seats: 2, Boards: ["A", "Z"] ) ) ).ShouldBe( HttpStatusCode.BadRequest );
		( await SetAsync( id, ann.Token, new LobbySettings( Seats: 2, Boards: ["B", "D"] ) ) ).ShouldBe( HttpStatusCode.OK );

		// changing the number of seats drops a choice that was made for another number
		( await SetAsync( id, ann.Token, new LobbySettings( Seats: 3, Boards: ["B", "D"] ) ) ).ShouldBe( HttpStatusCode.OK );
		( await GetAsync( id ) ).Settings.Boards.ShouldBeNull();
	}

	[Fact]
	public async Task ALobbyThatIsNotThere_IsNotFound() {
		( await _http.GetAsync( "/api/lobbies/nosuchlobby" ) ).StatusCode.ShouldBe( HttpStatusCode.NotFound );
		( await _http.GetAsync( "/api/lobbies/..%2Fescape" ) ).StatusCode.ShouldBe( HttpStatusCode.NotFound );
	}
}
