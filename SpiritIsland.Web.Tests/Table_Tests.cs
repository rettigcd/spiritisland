using System.Net;
using System.Net.Http.Json;
using SpiritIsland.Basegame;
using SpiritIsland.Web.Endpoints;
using SpiritIsland.Web.Multi;
using SpiritIsland.Web.View;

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
	async Task<(string Id, string[] Tokens)> StartedTableAsync( int seed = 5, string firstSpirit = RiverSurges.Name ) {
		var created = ( await ( await _http.PostAsJsonAsync( "/api/lobbies", new CreateLobbyRequest( "Ann", new LobbySettings( Seats: 2, Seed: seed ) ) ) ).Content.ReadFromJsonAsync<CreatedLobbyView>() )!;
		string id = created.Lobby.Id;
		var bo = ( await ( await _http.PostAsJsonAsync( $"/api/lobbies/{id}/join", new JoinLobbyRequest( "Bo" ) ) ).Content.ReadFromJsonAsync<JoinedView>() )!;
		await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/spirit", created.Token, new ChooseSpiritRequest( firstSpirit ) ) );
		await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/spirit", bo.Token, new ChooseSpiritRequest( VitalStrength.Name ) ) );
		await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/board", created.Token, new ChooseBoardRequest( "A" ) ) );
		await _http.SendAsync( Request( HttpMethod.Put, $"/api/lobbies/{id}/board", bo.Token, new ChooseBoardRequest( "B" ) ) );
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
	public async Task CardsDrawnAtATable_CantBeDrawnAgain_UntilTheActionIsSubmitted() {
		(string id, string[] tokens) = await StartedTableAsync();
		await ReachGrowthAsync( id, tokens );
		TableView before = await ViewAsync( id, tokens[0] );
		MenuAct gain = before.Menu.Acts!.First( a => a.Action.StartsWith( "Gain Power Card" ) && a.Target == RiverSurges.Name );
		Task<StepView> Step( params string[] picks ) => CallAsync<StepView>( HttpMethod.Post, $"/api/tables/{id}/step", tokens[0], new StepRequest( gain.Action, picks, gain.Target ) );

		( await Step() ).Locked.ShouldBeNull(); // (choosing the deck shows nothing yet)
		StepView drawn = await Step( "minor" );
		drawn.Locked!.Picks.ShouldBe( ["minor"] );
		string[] cards = [.. drawn.Next!.Decision.Options.Select( o => o.Id )];

		foreach( string[] picks in new string[][] { [], ["major"] } ) { // undo the draw, draw from the other deck
			StepView again = await Step( picks );
			again.Note.ShouldBe( Oracle.OracleService.UndoRefused );
			again.Next!.Decision.Options.Select( o => o.Id ).ShouldBe( cards );
		}
		SubmitView skipped = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( before.Version, gain.Action, ["major", cards[0]], gain.Target ) );
		skipped.Outcome.ShouldBe( "Rejected" );

		SubmitView accepted = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( before.Version, gain.Action, ["minor", cards[0]], gain.Target ) );
		accepted.Outcome.ShouldBe( "Accepted" );
		StepView next = await CallAsync<StepView>( HttpMethod.Post, $"/api/tables/{id}/step", tokens[0], new StepRequest( accepted.Table.Menu.Actions[0], [] ) );
		next.Locked.ShouldBeNull(); // (the action is done with)
		next.Note.ShouldBeNull();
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

	/// <summary> Each seat does the least it can (Growth: the first action, no cards, Done in Fast and Slow), so the Invaders win. </summary>
	async Task PlayToTheEndAsync( string id, string[] tokens ) {
		for( int turn = 0; turn < 600; ++turn ) {
			string token = tokens[turn % tokens.Length];
			TableView table = await ViewAsync( id, token );
			if( table.Result is not null ) return;
			if( table.Questions.Length > 0 ) {
				await CallAsync<TableView>( HttpMethod.Post, $"/api/tables/{id}/answer", token, new AnswerRequest( table.Questions[0].Id, table.Questions[0].Options[0] ) );
				continue;
			}
			if( table.Menu.Actions.Length == 0 ) continue;
			string action = table.Menu.Kind is "Fast" or "Slow" ? "Done" : table.Menu.Actions[0];
			var picks = new List<string>();
			for( int attempt = 0; attempt < 40; ++attempt ) {
				SubmitView done = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", token, new SubmitRequest( table.Version, action, [.. picks] ) );
				if( done.Outcome != "Incomplete" ) break;
				string[] options = [.. done.Next!.Decision.Options.Select( o => o.Id )];
				picks.Add( options.Contains( "Done" ) ? "Done" : options[0] );
			}
		}
		throw new InvalidOperationException( "the game did not end" );
	}

	[Fact]
	public async Task AGameThatEnds_ShowsItsResultToEverySeat_AndTakesNoMoreActions() {
		(string id, string[] tokens) = await StartedTableAsync();

		await PlayToTheEndAsync( id, tokens );

		foreach( string token in tokens ) {
			TableView table = await ViewAsync( id, token );
			table.Result.ShouldNotBeNull();
			table.Result.Outcome.ShouldBe( "Defeat" );
			table.Result.Cause.ShouldNotBeNullOrEmpty();
			table.Menu.Kind.ShouldBe( "GameOver" );
			table.Menu.Actions.ShouldBeEmpty();
		}
		( await _http.SendAsync( Request( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( 0, "Done", [] ) ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
		( await _http.SendAsync( Request( HttpMethod.Post, $"/api/tables/{id}/step", tokens[1], new StepRequest( "Done", [] ) ) ) ).StatusCode.ShouldBe( HttpStatusCode.Conflict );
		( await ViewAsync( id, tokens[1] ) ).Result!.Outcome.ShouldBe( "Defeat" ); // and it stays over
	}

	[Fact]
	public async Task AGrowthAction_IsOfferedWithTheSpiritItGrows_SoItCanBeDraggedOntoIt() {
		(string id, string[] tokens) = await StartedTableAsync();
		await ReachGrowthAsync( id, tokens );

		TableView table = await ViewAsync( id, tokens[0] );

		table.Menu.Kind.ShouldBe( "Growth" );
		table.Menu.Decision.ShouldNotBeNull();
		table.Menu.Acts.ShouldNotBeNull();
		table.Menu.Acts!.ShouldAllBe( a => a.Target == RiverSurges.Name ); // each growth action targets the spirit growing
		table.Menu.Decision!.Options.ShouldAllBe( o => o.Target.Kind == "act" && o.Target.ToSpirit == RiverSurges.Name );
		table.Menu.Acts.Select( a => a.Action ).ShouldBe( table.Menu.Actions ); // the same actions as the plain list

		// chosen together with its target, as a drag onto the spirit does
		MenuAct act = table.Menu.Acts.First( a => a.Action.StartsWith( "Place Presence" ) );
		SubmitView done = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( table.Version, act.Action, [], act.Target ) );
		done.Outcome.ShouldBe( "Incomplete" ); // it goes on to ask where the presence goes
	}

	[Fact]
	public async Task APowerInTheFastStep_IsOfferedWithTheLandsItCouldTarget_AndChosenWithOne() {
		(string id, string[] tokens) = await StartedTableAsync();
		TableView? fast = null;
		int seat = 0;
		for( int turn = 0; turn < 60 && fast is null; ++turn ) {
			seat = turn % 2;
			TableView view = await ViewAsync( id, tokens[seat] );
			if( view.Menu.Kind == "Fast" && view.Menu.Acts!.Any( a => a.Target is not null ) ) fast = view;
			else await TurnAsync( id, tokens[seat] );
		}
		fast.ShouldNotBeNull( "no seat reached a Fast step with a power that has targets" );

		MenuAct act = fast!.Menu.Acts!.First( a => a.Target is not null );
		OptionView option = fast.Menu.Decision!.Options.Single( o => o.Id == act.Id );
		option.Target.Kind.ShouldBe( "act" );
		( option.Target.ToSpace ?? option.Target.ToSpirit ).ShouldBe( act.Target ); // what the island and the spirit panel draw as a drop site
		fast.Menu.Acts!.Select( a => a.Id ).ShouldBeUnique();
		fast.Menu.Acts!.ShouldContain( a => a.Id == "Done" );

		SubmitView done = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[seat], new SubmitRequest( fast.Version, act.Action, [], act.Target ) );
		done.Outcome.ShouldBeOneOf( "Accepted", "Incomplete", "WaitingForAnotherSpirit" ); // the target was taken: the power did not ask for it

		SubmitView bad = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[seat], new SubmitRequest( done.Table.Version, act.Action, [], "A land that is not there" ) );
		bad.Outcome.ShouldBe( "Rejected" );
	}

	[Fact]
	public async Task TheInvaderPhase_RunsByItself_NobodyStartsItsActions() {
		(string id, string[] tokens) = await StartedTableAsync();
		await ReachGrowthAsync( id, tokens );

		// each seat does the least it can through Growth, playing cards and Fast; nobody ever sends an Invader action
		var stepsSeen = new HashSet<string>();
		for( int turn = 0; turn < 60; ++turn ) {
			string token = tokens[turn % 2];
			TableView table = await ViewAsync( id, token );
			stepsSeen.Add( table.Step );
			if( table.Step is "Slow" or "TimePasses" ) break;
			if( table.Questions.Length > 0 ) { // (an Invader action can ask another spirit: answer it, and the phase goes on)
				await CallAsync<TableView>( HttpMethod.Post, $"/api/tables/{id}/answer", token, new AnswerRequest( table.Questions[0].Id, table.Questions[0].Options[0] ) );
				continue;
			}
			if( table.Menu.Kind == "Invaders" ) { // seat 0 is only offered an Invader action that needs its decision
				StepView step = await CallAsync<StepView>( HttpMethod.Post, $"/api/tables/{id}/step", token, new StepRequest( table.Menu.Actions[0], [] ) );
				step.Outcome.ShouldBe( "NeedsPick", "seat 0 was left to start an Invader action that needs no decision" );
			}
			if( table.Menu.Actions.Length == 0 ) continue;
			string action = table.Menu.Kind is "Fast" or "Slow" ? "Done" : table.Menu.Actions[0];
			var picks = new List<string>();
			for( int attempt = 0; attempt < 30; ++attempt ) {
				SubmitView done = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", token, new SubmitRequest( table.Version, action, [.. picks] ) );
				if( done.Outcome != "Incomplete" ) break;
				string[] options = [.. done.Next!.Decision.Options.Select( o => o.Id )];
				picks.Add( options.Contains( "Done" ) ? "Done" : options[0] );
			}
		}

		TableView after = await ViewAsync( id, tokens[1] );
		after.Step.ShouldBeOneOf( "Slow", "TimePasses", "Growth" ); // the Invader phase ran after Fast without anybody starting its actions
		after.Log.ShouldContain( l => l.Step == "Invaders" && l.Kind == "invaders" );
	}

	[Fact]
	public async Task AStep_ShowsTheGameAsThePicksSoFarLeaveIt_WhileNothingIsApplied() {
		// Lightning's Swift Strike plays 2 cards a turn: after the first, the action still waits for the second (or Done)
		(string id, string[] tokens) = await StartedTableAsync( firstSpirit: LightningsSwiftStrike.Name );
		await ReachGrowthAsync( id, tokens );
		for( int turn = 0; turn < 10 && ( await ViewAsync( id, tokens[0] ) ).Menu.Kind != "PlayCards"; ++turn )
			await TurnAsync( id, tokens[0] );
		TableView table = await ViewAsync( id, tokens[0] );
		table.Menu.Kind.ShouldBe( "PlayCards" );

		StepView first = await CallAsync<StepView>( HttpMethod.Post, $"/api/tables/{id}/step", tokens[0], new StepRequest( "Play cards", [] ) );
		string card = first.Next!.Decision.Options.First( o => o.Card is not null ).Id;
		string cardName = first.Next.Decision.Options.First( o => o.Id == card ).Card!.Name;
		StepView second = await CallAsync<StepView>( HttpMethod.Post, $"/api/tables/{id}/step", tokens[0], new StepRequest( "Play cards", [card] ) );

		second.Outcome.ShouldBe( "NeedsPick" );
		second.Preview.ShouldNotBeNull();
		second.Preview.Spirits[0].InPlay.Select( c => c.Name ).ShouldContain( cardName ); // the card played shows in play
		second.Preview.Spirits[0].Hand.Select( c => c.Name ).ShouldNotContain( cardName );
		second.Preview.Spirits[1].Hand.ShouldBeEmpty(); // (the other seat's hand stays hidden in a preview too)
		( await ViewAsync( id, tokens[0] ) ).Game.Spirits[0].Hand.Select( c => c.Name ).ShouldContain( cardName ); // nothing was applied
	}

	[Fact]
	public async Task TheLog_HoldsWhatWasDone_ForBothSeats_InOrder() {
		(string id, string[] tokens) = await StartedTableAsync();
		for( int turn = 0; turn < 24; ++turn )
			await TurnAsync( id, tokens[turn % 2] );

		TableView first = await ViewAsync( id, tokens[0] );
		TableView second = await ViewAsync( id, tokens[1] );

		first.Log.ShouldNotBeEmpty();
		first.Log.ShouldAllBe( l => l.Text.Length > 0 );
		first.Log.ShouldAllBe( l => l.Step.Length > 0 ); // the step each line was made in
		first.Log.Select( l => l.Version ).ShouldBe( first.Log.Select( l => l.Version ).Order() ); // oldest first
		first.Log.Select( l => l.Seat ).Distinct().Count().ShouldBeGreaterThan( 1 ); // both seats did things
		first.Log.Select( l => ( l.Version, l.Text ) ).ShouldBe( second.Log.Select( l => ( l.Version, l.Text ) ) ); // the same log for everybody
		first.Log.Select( l => l.Kind ).Distinct().ShouldBeSubsetOf( ["phase", "invaders", "fear-blight", "bad", "move", "choice", "other"] );
		first.Log.ShouldContain( l => l.Kind == "choice" ); // each prompt and what was picked is kept
	}
}
