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

	async Task<HttpStatusCode> ChooseAsync( string id, string token, string? spirit, params string[] aspects )
		=> ( await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/spirit", token, new ChooseSpiritRequest( spirit, aspects ) ) ) ).StatusCode;

	async Task<LobbyView> GetAsync( string id, string? token = null )
		=> ( await ( await _http.SendAsync( Request( HttpMethod.Get, $"/api/lobbies/{id}", token ) ) ).Content.ReadFromJsonAsync<LobbyView>() )!;

	Task<HttpResponseMessage> BoardAsync( string id, string token, string? board )
		=> _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/board", token, new ChooseBoardRequest( board ) ) );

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
		( await GetAsync( id ) ).Seats.Select( s => s.Board ).ShouldBe( [Lobby.RandomBoard, Lobby.RandomBoard] ); // every seat starts with Random
		await BoardAsync( id, ann.Token, "A" );
		await BoardAsync( id, bo.Token, Lobby.RandomBoard );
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
		await BoardAsync( id, ann.Token, "A" );
		await BoardAsync( id, bo.Token, "B" );
		await BoardAsync( id, cy.Token, "C" );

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

	/// <summary> A table of two with spirits chosen and the given board choices, started. </summary>
	async Task<MultiGameRecord> StartWithAsync( string annBoard, string boBoard, int? seed = null ) {
		(CreatedLobbyView ann, string id) = await CreateAsync( new LobbySettings( Seats: 2, Seed: seed ) );
		JoinedView bo = await JoinAsync( id, "Bo" );
		await ChooseAsync( id, ann.Token, RiverSurges.Name );
		await ChooseAsync( id, bo.Token, VitalStrength.Name );
		( await BoardAsync( id, ann.Token, annBoard ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		( await BoardAsync( id, bo.Token, boBoard ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		( await StartAsync( id, ann.Token ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		return factory.Services.GetRequiredService<MultiGameHost>().Find( id )!;
	}

	[Fact]
	public async Task EachPlayer_ChoosesTheirOwnBoard() {
		MultiGameRecord game = await StartWithAsync( "C", "A" );

		game.Config.Boards.ShouldBe( ["C", "A"] );
	}

	[Fact]
	public async Task ABoardAnotherSeatTookFirst_IsRefused_WithTheBoardsStillFree_AndTheChoiceHeldStays() {
		(CreatedLobbyView ann, string id) = await CreateAsync();
		JoinedView bo = await JoinAsync( id, "Bo" );
		await BoardAsync( id, bo.Token, "D" );
		( await BoardAsync( id, ann.Token, "B" ) ).StatusCode.ShouldBe( HttpStatusCode.OK );

		HttpResponseMessage refused = await BoardAsync( id, bo.Token, "B" ); // Ann was first

		refused.StatusCode.ShouldBe( HttpStatusCode.Conflict );
		BoardTakenView taken = ( await refused.Content.ReadFromJsonAsync<BoardTakenView>() )!;
		taken.Error.ShouldContain( "B" );
		taken.FreeBoards.ShouldBe( GameSetup.Boards.Where( b => b != "B" ).ToArray() ); // (Bo's own board is one he can keep)
		( await GetAsync( id ) ).Seats.Select( s => s.Board ).ShouldBe( ["B", "D"] ); // Bo still has what he had

		// choosing again from the list works, and a board given up is free for the other player
		( await BoardAsync( id, bo.Token, taken.FreeBoards[0] ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		( await BoardAsync( id, ann.Token, "D" ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
	}

	[Fact]
	public async Task PlayersAskingForTheSameBoardAtOnce_OnlyOneGetsIt() {
		(CreatedLobbyView ann, string id) = await CreateAsync( new LobbySettings( Seats: 4 ) );
		string[] tokens = [ann.Token, ( await JoinAsync( id, "Bo" ) ).Token, ( await JoinAsync( id, "Cy" ) ).Token, ( await JoinAsync( id, "Di" ) ).Token];

		HttpResponseMessage[] answers = await Task.WhenAll( tokens.Select( token => BoardAsync( id, token, "E" ) ) );

		answers.Count( a => a.StatusCode == HttpStatusCode.OK ).ShouldBe( 1 );
		answers.Count( a => a.StatusCode == HttpStatusCode.Conflict ).ShouldBe( 3 );
		( await GetAsync( id ) ).Seats.Count( s => s.Board == "E" ).ShouldBe( 1 );
	}

	[Fact]
	public async Task RandomBoards_AreNeverRefused_AndAreDrawnFromTheBoardsNobodyChose() {
		// several seeds: the draw must never land on the board the other player chose, nor give two random seats the same one
		for( int seed = 1; seed <= 12; ++seed ) {
			MultiGameRecord mixed = await StartWithAsync( Lobby.RandomBoard, "C", seed );
			mixed.Config.Boards![1].ShouldBe( "C" );
			mixed.Config.Boards[0].ShouldNotBe( "C" );
			GameSetup.Boards.ShouldContain( mixed.Config.Boards[0] );

			MultiGameRecord both = await StartWithAsync( Lobby.RandomBoard, Lobby.RandomBoard, seed );
			both.Config.Boards!.Distinct().Count().ShouldBe( 2 );
		}
		MultiGameRecord again = await StartWithAsync( Lobby.RandomBoard, "C", 7 );
		again.Config.Boards.ShouldBe( ( await StartWithAsync( Lobby.RandomBoard, "C", 7 ) ).Config.Boards ); // the same seed draws the same
	}

	[Fact]
	public async Task CommandTheBeasts_IsOnForANewTable() {
		(CreatedLobbyView ann, _) = await CreateAsync();

		ann.Lobby.Settings.CommandTheBeasts.ShouldBeTrue();
	}

	[Fact]
	public async Task ASeatThatChoosesNoBoard_HasRandom_AndTheGameStarts() {
		(CreatedLobbyView ann, string id) = await CreateAsync();
		JoinedView bo = await JoinAsync( id, "Bo" );
		await ChooseAsync( id, ann.Token, RiverSurges.Name );
		await ChooseAsync( id, bo.Token, VitalStrength.Name );

		( await GetAsync( id ) ).Ready.ShouldBeTrue();
		( await StartAsync( id, ann.Token ) ).StatusCode.ShouldBe( HttpStatusCode.OK );

		factory.Services.GetRequiredService<MultiGameHost>().Find( id )!.Config.Boards!.Distinct().Count().ShouldBe( 2 );
	}

	[Fact]
	public async Task ABoardChoice_MustBeARealBoard_AndLeavingFreesIt() {
		(CreatedLobbyView ann, string id) = await CreateAsync();
		JoinedView bo = await JoinAsync( id, "Bo" );

		( await BoardAsync( id, ann.Token, "Z" ) ).StatusCode.ShouldBe( HttpStatusCode.BadRequest );
		( await BoardAsync( id, "not-a-token", "A" ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		await BoardAsync( id, bo.Token, "A" );
		await _http.SendAsync( Request( HttpMethod.Post, $"/api/lobbies/{id}/leave", bo.Token ) );

		( await BoardAsync( id, ann.Token, "A" ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
	}

	Task<HttpResponseMessage> RemoveAsync( string id, string token, int seat )
		=> _http.SendAsync( Request( HttpMethod.Post, $"/api/lobbies/{id}/remove", token, new RemovePlayerRequest( seat ) ) );

	[Fact]
	public async Task ShrinkingTheTable_ClosesTheGaps_AndThePlayersKeepWhatTheyHad() {
		(CreatedLobbyView ann, string id) = await CreateAsync( new LobbySettings( Seats: 3 ) );
		JoinedView bo = await JoinAsync( id, "Bo" );
		JoinedView cy = await JoinAsync( id, "Cy" );
		await ChooseAsync( id, cy.Token, VitalStrength.Name );
		await BoardAsync( id, cy.Token, "D" );

		// three players: there is no room for two seats
		( await SetAsync( id, ann.Token, new LobbySettings( Seats: 2 ) ) ).ShouldBe( HttpStatusCode.Conflict );

		// Bo (in the middle) leaves: now two players fit, and Cy moves down into Bo's number
		await _http.SendAsync( Request( HttpMethod.Post, $"/api/lobbies/{id}/leave", bo.Token ) );
		( await SetAsync( id, ann.Token, new LobbySettings( Seats: 2 ) ) ).ShouldBe( HttpStatusCode.OK );

		LobbyView seenByCy = await GetAsync( id, cy.Token );
		seenByCy.YourSeat.ShouldBe( 1 );
		seenByCy.Seats.Length.ShouldBe( 2 );
		seenByCy.Seats[1].Name.ShouldBe( "Cy" );
		seenByCy.Seats[1].Spirit.ShouldBe( VitalStrength.Name );
		seenByCy.Seats[1].Board.ShouldBe( "D" );
		( await GetAsync( id, ann.Token ) ).YourSeat.ShouldBe( 0 );
	}

	[Fact]
	public async Task TheCreator_CanRemoveAPlayer_WhoseSeatIsThenFree() {
		(CreatedLobbyView ann, string id) = await CreateAsync( new LobbySettings( Seats: 3 ) );
		JoinedView bo = await JoinAsync( id, "Bo" );
		JoinedView cy = await JoinAsync( id, "Cy" );
		await BoardAsync( id, bo.Token, "B" );

		( await RemoveAsync( id, cy.Token, 1 ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden ); // only the creator
		( await RemoveAsync( id, ann.Token, 0 ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict ); // not themselves
		( await RemoveAsync( id, ann.Token, 7 ) ).StatusCode.ShouldBe( HttpStatusCode.BadRequest );
		( await RemoveAsync( id, ann.Token, 1 ) ).StatusCode.ShouldBe( HttpStatusCode.OK );

		LobbyView after = await GetAsync( id, bo.Token );
		after.YourSeat.ShouldBeNull(); // Bo's token belongs to no seat now
		after.Seats.Select( s => s.Claimed ).ShouldBe( [true, false, true] );
		( await ChooseAsync( id, bo.Token, RiverSurges.Name ) ).ShouldBe( HttpStatusCode.Forbidden );
		( await BoardAsync( id, cy.Token, "B" ) ).StatusCode.ShouldBe( HttpStatusCode.OK ); // the board went with the player
		( await RemoveAsync( id, ann.Token, 1 ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict ); // nobody there
		( await JoinAsync( id, "Bo again" ) ).Seat.ShouldBe( 1 );
	}

	[Fact]
	public async Task NobodyIsRemoved_OnceTheGameHasStarted() {
		(CreatedLobbyView ann, string id) = await CreateAsync();
		JoinedView bo = await JoinAsync( id, "Bo" );
		await ChooseAsync( id, ann.Token, RiverSurges.Name );
		await ChooseAsync( id, bo.Token, VitalStrength.Name );
		await BoardAsync( id, ann.Token, "A" );
		await BoardAsync( id, bo.Token, "B" );
		await StartAsync( id, ann.Token );

		( await RemoveAsync( id, ann.Token, 1 ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
	}

	[Fact]
	public async Task ASpirit_CanTakeSeveralAspects_ButNotTwoThatReplaceTheSameThing() {
		(CreatedLobbyView ann, string id) = await CreateAsync();
		string lightning = LightningsSwiftStrike.Name;

		(await ChooseAsync( id, ann.Token, lightning, "Wind", "Immense" )).ShouldBe( HttpStatusCode.OK );
		(await GetAsync( id, ann.Token )).Seats[0].Aspects.ShouldBe( ["Wind", "Immense"] );
		(await ChooseAsync( id, ann.Token, lightning, "Pandemonium", "Sparking" )).ShouldBe( HttpStatusCode.BadRequest );
		(await ChooseAsync( id, ann.Token, lightning )).ShouldBe( HttpStatusCode.OK );
		(await GetAsync( id, ann.Token )).Seats[0].Aspects.ShouldBeEmpty();
	}

	[Fact]
	public void EveryCombinationOfAspectsThatDoNotClash_BuildsItsSpirit() {
		foreach( (string spirit, string[] aspects) in GameSetup.Aspects )
			for( int mask = 1; mask < 1 << aspects.Length; ++mask ) {
				string[] chosen = [.. aspects.Where( ( _, i ) => (mask & 1 << i) != 0 )];
				if( chosen.Any( a => chosen.Any( b => a != b && GameSetup.Clash( spirit, a, b ) ) ) ) continue;
				Should.NotThrow( () => GameSetup.Builder.BuildSpirits( [spirit], [.. chosen.Select( a => new AspectConfigKey( spirit, a ) )] ),
					$"{spirit}: {string.Join( ", ", chosen )}" );
			}
	}

	[Fact]
	public async Task ALobbyThatIsNotThere_IsNotFound() {
		( await _http.GetAsync( "/api/lobbies/nosuchlobby" ) ).StatusCode.ShouldBe( HttpStatusCode.NotFound );
		( await _http.GetAsync( "/api/lobbies/..%2Fescape" ) ).StatusCode.ShouldBe( HttpStatusCode.NotFound );
	}
}
