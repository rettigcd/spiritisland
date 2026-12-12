using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using SpiritIsland.Basegame;
using SpiritIsland.Web.Oracle;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Tests;

/// <summary> Hosts the app with its games in a throwaway directory. </summary>
public sealed class GamesFactory : WebApplicationFactory<Program> {
	public string GamesDir { get; } = Path.Combine( Path.GetTempPath(), "spiritisland-web-tests-" + Guid.NewGuid().ToString( "N" ) );

	protected override void ConfigureWebHost( IWebHostBuilder builder ) => builder.UseSetting( "GamesDir", GamesDir );

	/// <summary> Every client carries the access token, as the real client does. </summary>
	protected override void ConfigureClient( HttpClient client ) => client.DefaultRequestHeaders.Add( AccessToken.HeaderName, AccessToken.Value );

	protected override void Dispose( bool disposing ) {
		base.Dispose( disposing );
		if( disposing && Directory.Exists( GamesDir ) ) Directory.Delete( GamesDir, recursive: true );
	}
}

/// <summary>
/// Phase 1 of docs/WebClient-Plan.md: the oracle played through HTTP, with no UI. Games are only known to be safe to run
/// concurrently in separate execution contexts, which is what the server gives each request, so the one test that plays
/// two games at once is deliberate and the rest run one at a time.
/// </summary>
public class OracleEndpoint_Tests( GamesFactory factory ) : IClassFixture<GamesFactory> {

	static readonly NewGameRequest River = new( RiverSurges.Name, "A", Seed: 1 );

	#region setup and creating

	[Fact]
	public async Task Options_ListSpiritsBoardsAndAdversaries() {
		var options = await factory.CreateClient().GetFromJsonAsync<SetupOptions>( "/api/options" );

		options!.Spirits.ShouldContain( RiverSurges.Name );
		options.Boards.ShouldContain( "A" );
		options.Adversaries.ShouldNotBeEmpty();
		// each adversary's levels come with their rules, so they can be read before choosing
		AdversaryInfoView france = options.AdversaryInfo["France"];
		france.Levels.Select( l => l.Level ).ShouldBe( options.Adversaries["France"] );
		france.Levels.ShouldAllBe( l => l.Title != "" );
		france.LossCondition.ShouldNotBeNullOrEmpty();
	}

	[Fact]
	public async Task NewGame_WithAspects_KeepsThemForAReplay() {
		var player = new Player( factory );
		OracleResponse first = await player.NewAsync( new( "Lightning's Swift Strike", "A", 3, Aspects: ["Wind"] ) );

		StaticView setup = ( await factory.CreateClient().GetFromJsonAsync<StaticView>( $"/api/games/{first.GameId}/static" ) )!;
		setup.Setup.Aspects.ShouldBe( ["Wind"] );
	}

	[Theory]
	[InlineData( "No Such Aspect" )]
	[InlineData( "Pandemonium", "Sparking" )]
	public async Task NewGame_WithAnAspectItCannotHave_IsRefused( params string[] aspects ) {
		var response = await factory.CreateClient().PostAsJsonAsync( "/api/games", new NewGameRequest( "Lightning's Swift Strike", "A", 3, Aspects: aspects ) );
		response.StatusCode.ShouldBe( System.Net.HttpStatusCode.BadRequest );
	}

	[Fact]
	public async Task NewGame_KeepsWhetherItIsSetUpWithCommandTheBeasts() {
		foreach( bool beasts in new[] { true, false } ) {
			var player = new Player( factory );
			OracleResponse first = await player.NewAsync( River with { CommandTheBeasts = beasts } );

			StaticView fresh = ( await factory.CreateClient().GetFromJsonAsync<StaticView>( $"/api/games/{first.GameId}/static" ) )!;
			fresh.Setup.CommandTheBeasts.ShouldBe( beasts );
			// (it is kept with the game: later requests load it from the file)
			OracleResponse later = await player.ReadAsync();
			later.StaticVersion.ShouldBe( first.StaticVersion );
		}
	}

	[Fact]
	public async Task NewGame_ReturnsTheFirstDecision() {
		var player = new Player( factory );
		OracleResponse first = await player.NewAsync( River );

		first.CheckpointVersion.ShouldBe( 1 );
		first.Picks.ShouldBeEmpty();
		first.Result.ShouldBeNull();
		first.Decision.ShouldNotBeNull();
		first.Decision.Options.ShouldNotBeEmpty();
		first.Decision.Options.Select( o => o.Id ).ShouldBeUnique();
	}

	[Fact]
	public async Task NewGame_WithUnknownSpirit_Is400() {
		HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync( "/api/games", new NewGameRequest( "No Such Spirit", "A" ) );

		response.StatusCode.ShouldBe( HttpStatusCode.BadRequest );
		( await response.Content.ReadFromJsonAsync<ErrorView>() )!.Error.ShouldContain( "Unknown spirit" );
	}

	[Fact]
	public async Task NewGame_WithAnAdversary_Starts() {
		OracleResponse first = await new Player( factory ).NewAsync( new( RiverSurges.Name, "A", 2, "England", 1 ) );

		first.Decision.ShouldNotBeNull();
	}

	[Fact]
	public async Task Games_ListsTheGamesThatWereCreated() {
		var player = new Player( factory );
		OracleResponse first = await player.NewAsync( River );

		var games = await factory.CreateClient().GetFromJsonAsync<GameSummary[]>( "/api/games" );

		games!.ShouldContain( g => g.GameId == first.GameId && g.Spirit == RiverSurges.Name && !g.Over );
	}

	#endregion setup and creating

	#region playing

	[Fact]
	public async Task TakingTheFirstOptionEachTime_PlaysTheGameToTheEnd() {
		var player = new Player( factory );
		await player.NewAsync( River );

		int mostPending = 0;
		for( int step = 0; step < 2_000 && player.Last.Decision is not null; ++step ) {
			await player.PickAsync( player.Last.Decision.Options[0].Id );
			mostPending = Math.Max( mostPending, player.Last.Picks.Length );
			OracleSession.EnginesRunning.ShouldBe( 0, $"an engine task was left running after step {step}" );
		}

		player.Last.Decision.ShouldBeNull( "the game should have ended" );
		player.Last.Result.ShouldNotBeNull();
		player.Last.Result.Outcome.ShouldBeOneOf( "Victory", "Defeat" );
		// finished actions are dropped from the client's list, so it doesn't grow with the length of the game
		mostPending.ShouldBeLessThan( 25 );
	}

	[Fact]
	public async Task NoEngineIsLeftRunning_AfterAnyKindOfRequest() {
		var player = new Player( factory );
		OracleResponse first = await player.NewAsync( River );
		OracleSession.EnginesRunning.ShouldBe( 0, "after creating a game" );

		for( int i = 0; i < 8; ++i ) { // mid-action as well as at boundaries
			await player.PickAsync( player.Last.Decision!.Options[^1].Id );
			OracleSession.EnginesRunning.ShouldBe( 0, $"after pick {i}" );
		}
		await player.ReadAsync();
		OracleSession.EnginesRunning.ShouldBe( 0, "after reading" );
		await player.DecideRawAsync( player.Last.CheckpointVersion, ["not an option"] );
		OracleSession.EnginesRunning.ShouldBe( 0, "after a rejected pick" );
		await player.DecideRawAsync( 0, [] );
		OracleSession.EnginesRunning.ShouldBe( 0, "after a stale request" );
	}

	[Fact]
	public async Task RepeatingARequest_GivesTheSameAnswer() {
		var player = new Player( factory );
		await player.NewAsync( River );
		for( int i = 0; i < 6; ++i )
			await player.PickAsync( player.Last.Decision!.Options[0].Id );

		OracleResponse again = await player.ReadAsync();
		OracleResponse andAgain = await player.ReadAsync();

		again.ShouldBe( player.Last, new ResponseComparer() );
		andAgain.ShouldBe( player.Last, new ResponseComparer() );
	}

	[Fact]
	public async Task PicksMadeOneAtATime_GiveTheSameGameAsPicksSentTogether() {
		// One client sends each pick as it makes it; the other sends them all in a single request.
		var stepwise = new Player( factory );
		await stepwise.NewAsync( River );
		var all = new List<string>();
		for( int i = 0; i < 12 && stepwise.Last.Decision is not null; ++i ) {
			string pick = stepwise.Last.Decision.Options[^1].Id; // the last option, so this isn't the first-option test's game
			await stepwise.PickAsync( pick );
			all.Add( pick );
		}

		// Picks that finished an action are absorbed into a checkpoint the second game doesn't have, so it starts from
		// its own first checkpoint and sends everything.
		var together = new Player( factory );
		await together.NewAsync( River );
		HttpResponseMessage response = await together.DecideRawAsync( 1, [.. all] );
		response.StatusCode.ShouldBe( HttpStatusCode.OK );
		var result = ( await response.Content.ReadFromJsonAsync<OracleResponse>() )!;

		result.Decision.ShouldBe( stepwise.Last.Decision, new DecisionComparer() );
		Json( result.View ).ShouldBe( Json( stepwise.Last.View ) );
		result.Log.ShouldBe( stepwise.Last.Log ); // the log is the same whichever way the picks arrive
	}

	[Fact]
	public async Task GamesAreKeptOnDisk_SoAFreshHostContinuesThem() {
		using var first = new GamesFactory();
		var before = new Player( first );
		await before.NewAsync( River );
		for( int i = 0; i < 5; ++i )
			await before.PickAsync( before.Last.Decision!.Options[0].Id );

		using WebApplicationFactory<Program> second = first.WithWebHostBuilder( _ => { } ); // same directory, new host
		var after = new Player( second ) { Last = before.Last };
		OracleResponse continued = await after.ReadAsync();

		continued.ShouldBe( before.Last, new ResponseComparer() );
		await after.PickAsync( continued.Decision!.Options[0].Id ); // and it can go on from there
	}

	[Fact]
	public async Task TwoGamesPlayedAtTheSameTime_BothFinish() {
		static async Task<OracleResponse> PlayAsync( GamesFactory factory, NewGameRequest request ) {
			var player = new Player( factory );
			await player.NewAsync( request );
			for( int step = 0; step < 2_000 && player.Last.Decision is not null; ++step )
				await player.PickAsync( player.Last.Decision.Options[0].Id );
			return player.Last;
		}

		OracleResponse[] results = await Task.WhenAll(
			PlayAsync( factory, River ),
			PlayAsync( factory, new( RiverSurges.Name, "A", 3 ) ) );

		results.ShouldAllBe( r => r.Decision == null && r.Result != null );
		results[0].GameId.ShouldNotBe( results[1].GameId );
	}

	#endregion playing

	#region drawing cards can't be undone

	/// <summary> A new River game, its growth that gains a power card picked, and the Minor deck drawn from. </summary>
	async Task<(Player Player, string GainCard)> DrawFromMinorAsync() {
		var player = new Player( factory );
		await player.NewAsync( River );
		string gain = player.Last.Decision!.Options.First( o => o.Id.StartsWith( "Gain Power Card" ) ).Id;
		await player.PickAsync( gain );
		player.Last.LockedPicks.ShouldBe( 0 ); // (choosing the deck shows nothing yet)
		await player.PickAsync( "minor" );
		return (player, gain);
	}

	[Fact]
	public async Task DrawingCards_LocksThePicksThatDrewThem() {
		(Player player, string gain) = await DrawFromMinorAsync();

		player.Last.Picks.ShouldBe( [gain, "minor"] );
		player.Last.LockedPicks.ShouldBe( 2 );
		player.Last.Decision!.Prompt.ShouldContain( "Power Card" );
	}

	[Fact]
	public async Task UndoingADraw_GivesTheSameCardsBack() {
		(Player player, string gain) = await DrawFromMinorAsync();
		OracleResponse drawn = player.Last;

		foreach( string[] picks in new string[][] { [gain], [], [gain, "major"] } ) { // undo the deck, undo the whole action, draw from the other deck
			HttpResponseMessage response = await player.DecideRawAsync( drawn.CheckpointVersion, picks );
			response.StatusCode.ShouldBe( HttpStatusCode.OK );
			OracleResponse again = ( await response.Content.ReadFromJsonAsync<OracleResponse>() )!;
			again.Picks.ShouldBe( drawn.Picks );
			again.Note.ShouldBe( OracleService.UndoRefused );
			again.Decision.ShouldBe( drawn.Decision, new DecisionComparer() );
		}
	}

	[Fact]
	public async Task ReopeningAGame_ComesBackToTheCardsDrawn() {
		(Player player, _) = await DrawFromMinorAsync();

		HttpResponseMessage response = await player.DecideRawAsync( -1, [] ); // (another browser, with nothing saved)
		response.StatusCode.ShouldBe( HttpStatusCode.Conflict );
		OracleResponse current = ( await response.Content.ReadFromJsonAsync<OracleResponse>() )!;
		current.Picks.ShouldBe( player.Last.Picks );
		current.LockedPicks.ShouldBe( 2 );
	}

	[Fact]
	public async Task PicksAfterTheDraw_CanStillBeUndone() {
		(Player player, _) = await DrawFromMinorAsync();
		OracleResponse drawn = player.Last;

		await player.PickAsync( drawn.Decision!.Options[0].Id ); // keep a card: the growth is done, and the picks with it
		player.Last.LockedPicks.ShouldBe( 0 );
		player.Last.Note.ShouldBeNull();
	}

	#endregion drawing cards can't be undone

	#region rejecting

	[Fact]
	public async Task Rewind_GoesBackToTheStartOfThePreviousAction() {
		var player = new Player( factory );
		await player.NewAsync( River );
		player.Last.CanRewind.ShouldBeFalse( "there is nothing before the first action" );
		( await player.RewindRawAsync( player.Last.CheckpointVersion ) ).StatusCode.ShouldBe( HttpStatusCode.BadRequest );

		while( player.Last.CheckpointVersion < 2 )
			await player.PickAsync( player.Last.Decision!.Options[0].Id );
		OracleResponse previous = player.Last; // the start of an action
		previous.CanRewind.ShouldBeTrue();
		while( player.Last.CheckpointVersion < 3 )
			await player.PickAsync( player.Last.Decision!.Options[0].Id );
		player.Last.CheckpointVersion.ShouldBe( 3 );

		OracleResponse back = await player.RewindAsync();

		back.Decision!.Prompt.ShouldBe( previous.Decision!.Prompt );
		back.Decision.Options.Select( o => o.Id ).ShouldBe( previous.Decision.Options.Select( o => o.Id ) );
		back.Picks.ShouldBeEmpty();
		back.Log.Select( l => l.Text ).ShouldBe( previous.Log.Select( l => l.Text ), "what was rewound did not happen, so it is not in the log" );
		back.CheckpointVersion.ShouldBeGreaterThan( 3 );
		back.CanRewind.ShouldBeTrue( "the first action's start is still there" );
		( await player.ReadAsync() ).Decision!.Prompt.ShouldBe( previous.Decision.Prompt ); // and it is kept
		await player.RewindAsync();
		player.Last.CanRewind.ShouldBeFalse();
		OracleSession.EnginesRunning.ShouldBe( 0 );
	}

	[Fact]
	public async Task Rewind_WithAStaleCheckpoint_Is409() {
		var player = new Player( factory );
		await player.NewAsync( River );
		while( player.Last.CheckpointVersion < 2 )
			await player.PickAsync( player.Last.Decision!.Options[0].Id );

		( await player.RewindRawAsync( 1 ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
	}

	[Fact]
	public async Task StaleCheckpoint_Is409_WithTheCurrentState() {
		var player = new Player( factory );
		await player.NewAsync( River );
		while( player.Last.CheckpointVersion == 1 ) // play until an action finishes and the checkpoint moves
			await player.PickAsync( player.Last.Decision!.Options[0].Id );
		OracleResponse current = player.Last;

		HttpResponseMessage response = await player.DecideRawAsync( 1, [current.Decision!.Options[0].Id] );

		response.StatusCode.ShouldBe( HttpStatusCode.Conflict );
		var body = ( await response.Content.ReadFromJsonAsync<OracleResponse>() )!;
		body.CheckpointVersion.ShouldBe( current.CheckpointVersion );
		body.Picks.ShouldBeEmpty();
		body.Decision.ShouldNotBeNull();
	}

	[Fact]
	public async Task PickThatIsNotOffered_Is400_AndChangesNothing() {
		var player = new Player( factory );
		OracleResponse first = await player.NewAsync( River );

		HttpResponseMessage response = await player.DecideRawAsync( first.CheckpointVersion, ["not an option"] );

		response.StatusCode.ShouldBe( HttpStatusCode.BadRequest );
		( await response.Content.ReadFromJsonAsync<ErrorView>() )!.Error.ShouldContain( "is not an offered option" );
		( await player.ReadAsync() ).ShouldBe( first, new ResponseComparer() );
	}

	[Fact]
	public async Task UnknownGame_Is404() {
		HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync( "/api/games/nosuchgame/decide", new DecideRequest( 1, [] ) );

		response.StatusCode.ShouldBe( HttpStatusCode.NotFound );
	}

	[Fact]
	public async Task GameIdThatIsNotAnId_Is404() {
		HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync( "/api/games/..%2F..%2Fsecret/decide", new DecideRequest( 1, [] ) );

		response.StatusCode.ShouldBe( HttpStatusCode.NotFound );
	}

	[Fact]
	public async Task PickAfterTheGameIsOver_Is400_ButItCanStillBeRead() {
		var player = new Player( factory );
		await player.NewAsync( River );
		for( int step = 0; step < 2_000 && player.Last.Decision is not null; ++step )
			await player.PickAsync( player.Last.Decision.Options[0].Id );
		OracleResponse over = player.Last;
		over.Result.ShouldNotBeNull();

		HttpResponseMessage response = await player.DecideRawAsync( over.CheckpointVersion, ["anything"] );
		OracleResponse read = await player.ReadAsync();

		response.StatusCode.ShouldBe( HttpStatusCode.BadRequest );
		read.ShouldBe( over, new ResponseComparer() );
	}

	#endregion rejecting

	#region the log and prompt details

	[Fact]
	public async Task NewGame_StartsTheLog() {
		OracleResponse first = await new Player( factory ).NewAsync( River );

		first.Log.ShouldContain( l => l.Kind == "phase" && l.Text.Contains( "Round 1" ) );
	}

	[Fact]
	public async Task TheLog_KeepsEverythingThatHappened_WhenTheGameMovesOn() {
		var player = new Player( factory );
		OracleResponse before = await player.NewAsync( River );
		// play until the log has grown and the checkpoint has moved on: what happened before is now before the checkpoint
		for( int i = 0; i < 80 && ( player.Last.Log.Length <= before.Log.Length || player.Last.CheckpointVersion == before.CheckpointVersion ); ++i )
			await player.PickAsync( player.Last.Decision!.Options[0].Id );

		player.Last.CheckpointVersion.ShouldBeGreaterThan( before.CheckpointVersion );
		player.Last.Log.Length.ShouldBeGreaterThan( before.Log.Length );
		player.Last.Log.Take( before.Log.Length ).ShouldBe( before.Log );

		// and asking again later - the picks since the checkpoint are replayed - neither loses nor repeats any of it
		( await player.ReadAsync() ).Log.ShouldBe( player.Last.Log );

		// each prompt and what was picked is kept, so a saved game can be read back
		player.Last.Log.ShouldContain( l => l.Kind == "choice" && l.Text.Contains( ": " ) );
	}

	[Fact]
	public async Task TheLog_IsKeptOnDisk_SoAFreshHostHasIt() {
		var player = new Player( factory );
		await player.NewAsync( River );
		while( player.Last.CheckpointVersion < 3 )
			await player.PickAsync( player.Last.Decision!.Options[0].Id );
		OracleResponse last = player.Last;

		using WebApplicationFactory<Program> fresh = factory.WithWebHostBuilder( _ => { } ); // same directory, new host
		var other = new Player( fresh ) { Last = last };
		( await other.ReadAsync() ).Log.ShouldBe( last.Log );
	}

	[Fact]
	public async Task StaleCheckpoint_ResponseCarriesTheLog() {
		var player = new Player( factory );
		await player.NewAsync( River );
		while( player.Last.CheckpointVersion == 1 )
			await player.PickAsync( player.Last.Decision!.Options[0].Id );
		OracleResponse current = player.Last;

		HttpResponseMessage response = await player.DecideRawAsync( 1, [] );

		response.StatusCode.ShouldBe( HttpStatusCode.Conflict );
		( await response.Content.ReadFromJsonAsync<OracleResponse>() )!.Log.ShouldBe( current.Log );
	}

	[Fact]
	public async Task PlayPowerCardPrompt_HasItsNumbersSpelledOut() {
		var player = new Player( factory );
		await player.NewAsync( River );
		for( int i = 0; i < 40 && !player.Last.Decision!.Prompt.StartsWith( "Play power card" ); ++i )
			await player.PickAsync( player.Last.Decision.Options[0].Id );

		player.Last.Decision!.Prompt.ShouldStartWith( "Play power card" );
		player.Last.Decision.Details.ShouldNotBeNull().ShouldMatch( @"^Energy: \d+\. Card plays left: \d+\.$" );
	}

	#endregion the log and prompt details

	#region card text

	[Fact]
	public async Task CardsInHand_HaveTheirText() {
		OracleResponse first = await new Player( factory ).NewAsync( River );

		CardView[] hand = first.View.Spirits.Single().Hand;
		hand.ShouldNotBeEmpty();
		foreach( CardView card in hand ) {
			card.Instructions.ShouldNotBeNullOrWhiteSpace( card.Name );
			card.Range.ShouldNotBeNullOrWhiteSpace( card.Name );
			card.Target.ShouldNotBeNullOrWhiteSpace( card.Name );
		}
	}

	[Fact]
	public async Task ChoosingACardToGain_ShowsEachCardsText() {
		var player = new Player( factory );
		await player.NewAsync( River );
		// take the first option until the decision is a choice of cards (gaining a power card)
		for( int i = 0; i < 60 && !player.Last.Decision!.Options.Any( o => o.Card is not null ); ++i )
			await player.PickAsync( player.Last.Decision.Options[0].Id );

		OptionView[] cards = [.. player.Last.Decision!.Options.Where( o => o.Card is not null )];
		cards.ShouldNotBeEmpty( "no decision offered cards" );
		foreach( OptionView option in cards ) {
			option.Card!.Instructions.ShouldNotBeNullOrWhiteSpace( option.Label );
			option.Label.ShouldContain( option.Card.Name );
		}
	}

	#endregion card text

	/// <summary> What a browser holds: the last response, whose pending picks it adds to. </summary>
	sealed class Player( WebApplicationFactory<Program> host ) {
		readonly HttpClient _http = host.CreateClient();
		public OracleResponse Last { get; set; } = null!;

		public async Task<OracleResponse> NewAsync( NewGameRequest request ) {
			HttpResponseMessage response = await _http.PostAsJsonAsync( "/api/games", request );
			response.StatusCode.ShouldBe( HttpStatusCode.OK, await response.Content.ReadAsStringAsync() );
			return Last = ( await response.Content.ReadFromJsonAsync<OracleResponse>() )!;
		}

		public Task<HttpResponseMessage> DecideRawAsync( int checkpointVersion, string[] picks )
			=> _http.PostAsJsonAsync( $"/api/games/{Last.GameId}/decide", new DecideRequest( checkpointVersion, picks ) );

		public Task<HttpResponseMessage> RewindRawAsync( int checkpointVersion )
			=> _http.PostAsJsonAsync( $"/api/games/{Last.GameId}/rewind", new RewindRequest( checkpointVersion ) );

		public async Task<OracleResponse> RewindAsync() {
			HttpResponseMessage response = await RewindRawAsync( Last.CheckpointVersion );
			response.StatusCode.ShouldBe( HttpStatusCode.OK, await response.Content.ReadAsStringAsync() );
			return Last = ( await response.Content.ReadFromJsonAsync<OracleResponse>() )!;
		}

		/// <summary> Makes one more pick on top of the ones already pending. </summary>
		public async Task<OracleResponse> PickAsync( string option ) {
			HttpResponseMessage response = await DecideRawAsync( Last.CheckpointVersion, [.. Last.Picks, option] );
			response.StatusCode.ShouldBe( HttpStatusCode.OK, await response.Content.ReadAsStringAsync() );
			return Last = ( await response.Content.ReadFromJsonAsync<OracleResponse>() )!;
		}

		/// <summary> Asks again with the picks already pending, adding none. Doesn't change <see cref="Last"/>. </summary>
		public async Task<OracleResponse> ReadAsync() {
			HttpResponseMessage response = await DecideRawAsync( Last.CheckpointVersion, Last.Picks );
			response.StatusCode.ShouldBe( HttpStatusCode.OK, await response.Content.ReadAsStringAsync() );
			return ( await response.Content.ReadFromJsonAsync<OracleResponse>() )!;
		}
	}

	// Records holding arrays don't compare by value, so compare the parts that matter.
	static string Json<T>( T value ) => System.Text.Json.JsonSerializer.Serialize( value );

	sealed class DecisionComparer : IEqualityComparer<DecisionView?> {
		public bool Equals( DecisionView? a, DecisionView? b )
			=> a is null ? b is null : b is not null && a.Prompt == b.Prompt && a.Options.SequenceEqual( b.Options );
		public int GetHashCode( DecisionView? d ) => d?.Prompt.GetHashCode() ?? 0;
	}

	sealed class ResponseComparer : IEqualityComparer<OracleResponse> {
		public bool Equals( OracleResponse? a, OracleResponse? b )
			=> a is null ? b is null : b is not null
				&& a.GameId == b.GameId && a.CheckpointVersion == b.CheckpointVersion && a.Picks.SequenceEqual( b.Picks )
				&& Json( a.View ) == Json( b.View ) && new DecisionComparer().Equals( a.Decision, b.Decision ) && a.Result == b.Result
				&& a.Log.SequenceEqual( b.Log );
		public int GetHashCode( OracleResponse r ) => HashCode.Combine( r.GameId, r.CheckpointVersion );
	}
}
