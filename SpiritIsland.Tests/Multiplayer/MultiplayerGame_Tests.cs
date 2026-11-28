using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;

namespace SpiritIsland.Tests.Multiplayer;

public class MultiplayerGame_Tests {

	static (MultiplayerGame game, Spirit first, Spirit second) NewGame() {
		GameState gs = new GameConfiguration().ConfigSpirits( VitalStrength.Name, RiverSurges.Name ).ConfigBoards( "A", "B" ).BuildGame();
		var game = new MultiplayerGame( gs );
		return (game, gs.Spirits[0], gs.Spirits[1]);
	}

	/// <summary> An action offered during Init, so a test can put something in a spirit's first menu. </summary>
	class InitAction( string title, Func<Spirit, Task> act ) : IActionFactory {
		public string Title => title;
		string IOption.Text => title;
		public Task ActivateAsync( Spirit self ) => act( self );
		public bool CouldActivateDuring( Phase speed, Spirit spirit ) => speed == Phase.Init;
	}

	static void GivesInitAction( Spirit spirit, string title, Func<Spirit, Task>? act = null )
		=> spirit.AddActionFactory( new InitAction( title, act ?? (_ => Task.CompletedTask) ) );

	[Fact]
	public void StartsInInit_WithVersionZero_AndNobodyDone() {
		var (game, _, _) = NewGame();

		game.Step.ShouldBe( SyncStep.Init );
		game.Version.ShouldBe( 0 );
		game.GameState.Phase.ShouldBe( Phase.Init );
		game.Lockstep.WaitingOn.ShouldBe( [0, 1] );
		game.Result.ShouldBeNull();
	}

	[Fact]
	public async Task ASpiritWithNothingToDoInInit_IsMarkedDone_AndToldWhoIsStillWorking() {
		var (game, first, _) = NewGame();

		PendingMenu menu = await game.AdvanceAsync( first );

		menu.Kind.ShouldBe( MenuKind.Waiting );
		menu.WaitingOn.ShouldBe( [1] );
		game.Lockstep.IsDone( 0 ).ShouldBeTrue();
		game.Version.ShouldBe( 1 ); // being marked done is a committed action
	}

	[Fact]
	public async Task AskingAgainWhileWaiting_ChangesNothing() {
		var (game, first, _) = NewGame();
		await game.AdvanceAsync( first );

		PendingMenu menu = await game.AdvanceAsync( first );

		menu.Kind.ShouldBe( MenuKind.Waiting );
		game.Version.ShouldBe( 1 );
	}

	[Fact]
	public async Task WhenTheLastSpiritIsDone_EveryoneMovesToGrowth() {
		var (game, first, second) = NewGame();
		var events = new List<string>();
		game.SpiritDone += seat => events.Add( "done" + seat );
		game.StepChanged += step => events.Add( step.ToString() );
		await game.AdvanceAsync( first );

		PendingMenu menu = await game.AdvanceAsync( second ); // the last one: the step moves on and it gets its first Growth menu

		menu.Kind.ShouldBe( MenuKind.Growth );
		game.Step.ShouldBe( SyncStep.Growth );
		game.GameState.Phase.ShouldBe( Phase.Growth );
		game.Version.ShouldBe( 2 );
		events.ShouldBe( ["done0", "done1", "Growth"] );
	}

	[Fact]
	public async Task TheSpiritThatWasDoneFirst_AlsoSeesItsGrowthMenu() {
		var (game, first, second) = NewGame();
		await game.AdvanceAsync( first );
		await game.AdvanceAsync( second );

		PendingMenu menu = await game.AdvanceAsync( first );

		menu.Kind.ShouldBe( MenuKind.Growth );
		menu.Options.ShouldNotBeEmpty();
	}

	[Fact]
	public async Task ChoosingAnAction_CommitsIt_AndBumpsTheVersionForTheChoice() {
		var (game, first, _) = NewGame();
		bool acted = false;
		GivesInitAction( first, "Do a thing", _ => { acted = true; return Task.CompletedTask; } );
		var commits = new List<(int seat, int version)>();
		game.ActionCommitted += ( seat, version ) => commits.Add( (seat, version) );
		PendingMenu menu = await game.AdvanceAsync( first );
		menu.Kind.ShouldBe( MenuKind.Init );
		menu.Options.Select( o => o.Title ).ShouldBe( ["Do a thing"] );

		PendingMenu next = await game.ChooseAsync( first, 0 );

		acted.ShouldBeTrue();
		next.Kind.ShouldBe( MenuKind.Waiting ); // nothing left to do in Init, so it is marked done too
		commits.ShouldBe( [(0, 1), (0, 2)] ); // the choice, then being done
		game.Version.ShouldBe( 2 );
	}

	[Fact]
	public async Task ChoosingWhenDone_IsRejected_AndChangesNothing() {
		var (game, first, _) = NewGame();
		await game.AdvanceAsync( first ); // done with Init
		int version = game.Version;

		await Should.ThrowAsync<InvalidOperationException>( () => game.ChooseAsync( first, 0 ) );

		game.Version.ShouldBe( version );
	}

	[Fact]
	public async Task ASpiritThatIsNotInTheGame_IsRejected() {
		var (game, _, _) = NewGame();

		await Should.ThrowAsync<ArgumentException>( () => game.AdvanceAsync( new TestSpirit() ) );
	}

	[Fact]
	public async Task OnlyOneActionIsCommittedAtATime() {
		var (game, first, second) = NewGame();
		var order = new List<string>();
		var firstStarted = new TaskCompletionSource();
		var release = new TaskCompletionSource();
		GivesInitAction( first, "Slow one", async _ => {
			order.Add( "first starts" );
			firstStarted.SetResult();
			await release.Task;
			order.Add( "first ends" );
		} );
		GivesInitAction( second, "Quick one", _ => { order.Add( "second" ); return Task.CompletedTask; } );
		await game.AdvanceAsync( first );
		await game.AdvanceAsync( second );
		Task<PendingMenu> firstChoice = game.ChooseAsync( first, 0 );
		await firstStarted.Task;

		Task<PendingMenu> secondChoice = game.ChooseAsync( second, 0 ); // must wait for the first to finish
		await Task.Delay( 200 );
		secondChoice.IsCompleted.ShouldBeFalse();
		order.ShouldBe( ["first starts"] );
		release.SetResult();
		await Task.WhenAll( firstChoice, secondChoice );

		order.ShouldBe( ["first starts", "first ends", "second"] );
		game.Step.ShouldBe( SyncStep.Growth ); // both were done with Init
	}

	[Fact]
	public async Task GameOverFromOneSpirit_EndsTheGameForEveryone() {
		var (game, first, second) = NewGame();
		GivesInitAction( first, "Lose", _ => { GameOverException.Lost( "test" ); return Task.CompletedTask; } );
		await game.AdvanceAsync( first );

		PendingMenu menu = await game.ChooseAsync( first, 0 );

		menu.Kind.ShouldBe( MenuKind.GameOver );
		game.Result.ShouldNotBeNull();
		game.GameState.Result.ShouldBeSameAs( game.Result );
		( await game.AdvanceAsync( second ) ).Kind.ShouldBe( MenuKind.GameOver );
		( await game.ChooseAsync( second, 0 ) ).Kind.ShouldBe( MenuKind.GameOver );
	}

	/// <summary> Picks the first option of the menu and answers each sub-decision with its first option, until the choice is done. </summary>
	static async Task<PendingMenu> ChooseFirstAnsweringEverything( MultiplayerGame game, Spirit spirit, int index = 0 ) {
		Task<PendingMenu> chosen = game.ChooseAsync( spirit, index );
		while( !chosen.IsCompleted ) {
			if( spirit.Portal.WaitForNext( 50 ) )
				new VirtualUser( spirit ).NextDecision.ChooseFirst();
		}
		return await chosen;
	}

	/// <summary> Plays Growth (its actions, then its cards) and ends Fast for every spirit: the game is then in the Invader phase. </summary>
	static async Task ReachTheInvaderPhase( MultiplayerGame game ) {
		foreach( Spirit spirit in game.Spirits ) {
			PendingMenu menu = await game.AdvanceAsync( spirit );
			while( menu.Kind == MenuKind.Init )
				menu = await ChooseFirstAnsweringEverything( game, spirit );
		}
		foreach( Spirit spirit in game.Spirits ) {
			PendingMenu menu = await game.AdvanceAsync( spirit );
			while( menu.Kind == MenuKind.Growth )
				menu = await ChooseFirstAnsweringEverything( game, spirit );
			if( menu.Kind == MenuKind.PlayCards )
				await ChooseFirstAnsweringEverything( game, spirit );
		}
		game.Step.ShouldBe( SyncStep.Fast );
		foreach( Spirit spirit in game.Spirits ) {
			PendingMenu menu = await game.AdvanceAsync( spirit );
			if( menu.Kind == MenuKind.Fast )
				await game.ChooseAsync( spirit, MultiplayerGame.Done );
		}
		game.Step.ShouldBe( SyncStep.Invaders );
	}

	/// <summary>
	/// Seat 0 runs the next action of the Invader phase. What seat 0 is asked it answers with its first option, as it goes; a decision of
	/// another spirit stops the action, and that spirit is asked on its side channel and answers with its first option. Returns the seats in
	/// the order they were asked.
	/// </summary>
	static async Task<List<int>> RunActionAnsweringEverything( MultiplayerGame game ) {
		var asked = new List<int>();
		Spirit owner = game.Spirits[0];
		Task<PendingMenu> action = game.ChooseAsync( owner, 0 );
		while( !action.IsCompleted ) {
			if( owner.Portal.WaitForNext( 20 ) ) {
				asked.Add( 0 );
				new VirtualUser( owner ).NextDecision.ChooseFirst();
			}
		}
		await action;
		while( game.Spirits.SelectMany( s => game.QuestionsFor( s ) ).FirstOrDefault() is { } question ) {
			asked.Add( question.Seat );
			await game.AnswerAsync( game.Spirits[question.Seat], question.Id, 0 );
		}
		return asked;
	}

	[Fact]
	public async Task EachSpiritPlaysItsOwnGrowthAndCards_ThenFastBeginsForEveryone() {
		var (game, first, second) = NewGame();
		await game.AdvanceAsync( first );
		await game.AdvanceAsync( second );

		// Growth: each spirit works through its own growth actions and then its cards, in its own order.
		foreach( Spirit spirit in new[] { second, first } ) {
			PendingMenu menu = await game.AdvanceAsync( spirit );
			while( menu.Kind == MenuKind.Growth )
				menu = await ChooseFirstAnsweringEverything( game, spirit );
			menu.Kind.ShouldBe( MenuKind.PlayCards );
			game.Step.ShouldBe( SyncStep.Growth );
			menu = await ChooseFirstAnsweringEverything( game, spirit ); // play cards
			if( spirit == second )
				menu.Kind.ShouldBe( MenuKind.Waiting ); // the other spirit is still in Growth
		}

		game.Step.ShouldBe( SyncStep.Fast );
		game.GameState.Phase.ShouldBe( Phase.Fast );
	}

	#region The Invader phase

	[Fact]
	public async Task TheInvaderPhase_IsSeatZerosToStart_AndEveryoneElseWaits() {
		var (game, first, second) = NewGame();
		await ReachTheInvaderPhase( game );
		game.GameState.Phase.ShouldBe( Phase.Invaders );

		PendingMenu seat0 = await game.AdvanceAsync( first );
		PendingMenu seat1 = await game.AdvanceAsync( second );

		seat0.Kind.ShouldBe( MenuKind.Invaders );
		game.NextInvaderAction.ShouldBe( new InvaderAction( "Fear", "Pre-invader actions" ) );
		seat1.Kind.ShouldBe( MenuKind.Waiting );
		seat1.WaitingOn.ShouldBe( [0] );
		await Should.ThrowAsync<InvalidOperationException>( () => game.ChooseAsync( second, 0 ) );
	}

	[Fact]
	public async Task TheInvaderPhase_RunsOneActionAtATime_ThenMovesEveryoneToSlow() {
		var (game, first, second) = NewGame();
		await ReachTheInvaderPhase( game );
		var actions = new List<InvaderAction>();
		var steps = new List<SyncStep>();
		game.StepChanged += steps.Add;
		int version = game.Version;

		PendingMenu menu = await game.AdvanceAsync( first );
		while( menu.Kind == MenuKind.Invaders ) {
			actions.Add( game.NextInvaderAction! );
			game.Step.ShouldBe( SyncStep.Invaders ); // nobody moves on until the phase has run all its actions
			menu = await game.ChooseAsync( first, 0 );
		}

		// no Fear cards; the gates then run in order, each card's lands one by one
		actions.First().ShouldBe( new InvaderAction( "Fear", "Pre-invader actions" ) );
		actions.Last().ShouldBe( new InvaderAction( "Explore", "Advance the Invader deck" ) );
		List<InvaderAction> lands = [.. actions.Skip( 1 ).SkipLast( 1 )];
		lands.ShouldNotBeEmpty();
		lands.ShouldAllBe( u => u.Label.StartsWith( u.Gate + ": " ) );
		string[] gateOrder = ["Ravage", "Build", "Explore"];
		lands.Select( u => Array.IndexOf( gateOrder, u.Gate ) ).ShouldBe( [.. lands.Select( u => Array.IndexOf( gateOrder, u.Gate ) ).Order()] ); // Ravage, then Build, then Explore
		lands.Select( u => u.Gate ).Distinct().ShouldContain( "Explore" );
		steps.ShouldBe( [SyncStep.Slow] );
		game.GameState.Phase.ShouldBe( Phase.Slow );
		game.Version.ShouldBeGreaterThanOrEqualTo( version + actions.Count ); // a commit for every action
	}

	[Fact]
	public async Task EachFearCard_IsResolvedBeforeTheNext_AndEachSpiritAnswersItsOwnPart() {
		var (game, first, second) = NewGame();
		await ReachTheInvaderPhase( game );
		GameState gs = game.GameState;
		// Retreat and Wary of the Interior: "each player ... Explorers from an Inland land". Give each board an inland land with Explorers.
		foreach( Board board in gs.Island.Boards ) {
			Space inland = board.Spaces.ScopeTokens().First( s => !s.SpaceSpec.IsOcean && !s.SpaceSpec.IsCoastal );
			inland.Given_HasTokens( "2E@1" );
		}
		gs.Fear.ActivatedCards.Push( new Retreat() );
		gs.Fear.ActivatedCards.Push( new WaryOfTheInterior() ); // on top: it is resolved first

		var cards = new List<(string Label, List<int> Asked)>();
		PendingMenu menu = await game.AdvanceAsync( first );
		while( menu.Kind == MenuKind.Invaders && game.NextInvaderAction!.Gate == "Fear" ) {
			string label = game.NextInvaderAction.Label;
			List<int> asked = await RunActionAnsweringEverything( game );
			cards.Add( (label, asked) );
			menu = await game.AdvanceAsync( first );
		}

		cards.Select( c => c.Label ).ShouldBe( ["Pre-invader actions", "Fear card: Wary of the Interior", "Fear card: Retreat"] );
		foreach( var (label, asked) in cards.Where( c => c.Label.StartsWith( "Fear card" ) ) ) {
			asked.Distinct().Order().ShouldBe( [0, 1] ); // both spirits answered their own part
			asked.ShouldBe( [.. asked.Order()] ); // spirit 0's part before spirit 1's
		}
		game.NextInvaderAction!.Gate.ShouldNotBe( "Fear" ); // the Fear gate is finished before the next one starts
	}

	/// <summary>
	/// Runs the Invader phase (seat 0 starts every action) and ends Slow for every spirit: the game is then in TimePasses.
	/// <paramref name="duringTheRound"/> runs once the Invader phase has begun, for what a power would have added during the round.
	/// </summary>
	static async Task ReachTimePasses( MultiplayerGame game, Action? duringTheRound = null ) {
		await ReachTheInvaderPhase( game );
		duringTheRound?.Invoke();
		PendingMenu menu = await game.AdvanceAsync( game.Spirits[0] );
		while( menu.Kind == MenuKind.Invaders )
			menu = await game.ChooseAsync( game.Spirits[0], 0 );
		game.Step.ShouldBe( SyncStep.Slow );
		foreach( Spirit spirit in game.Spirits ) {
			menu = await game.AdvanceAsync( spirit );
			if( menu.Kind == MenuKind.Slow )
				await game.ChooseAsync( spirit, MultiplayerGame.Done );
		}
		game.Step.ShouldBe( SyncStep.TimePasses );
	}

	#endregion The Invader phase

	#region Time Passes

	/// <summary> The card is in play and the spirit has a "reclaim 1 played card instead of discarding" waiting for Time Passes (as Gift of Constancy leaves it). </summary>
	static void PlayACardWithAReclaimPending( MultiplayerGame game, Spirit spirit, PowerCard card ) {
		if( !spirit.InPlay.Contains( card ) ) { // (the first card may already have been played in Growth)
			spirit.Hand.Remove( card );
			spirit.InPlay.Add( card );
		}
		game.GameState.AddTimePassesAction( new Reclaim1InsteadOfDiscard( spirit ) );
	}

	[Fact]
	public async Task TimePasses_RunsTheResetOnce_WhenTheLastSpiritIsDone_ThenTheNextRoundBegins() {
		var (game, first, second) = NewGame();
		await ReachTimePasses( game );
		int round = game.GameState.RoundNumber;
		var steps = new List<SyncStep>();
		game.StepChanged += steps.Add;

		PendingMenu waiting = await game.AdvanceAsync( second ); // nothing to answer: done, but the other spirit is not
		game.GameState.RoundNumber.ShouldBe( round ); // the reset has not run
		waiting.Kind.ShouldBe( MenuKind.Waiting );
		waiting.WaitingOn.ShouldBe( [0] );

		PendingMenu menu = await game.AdvanceAsync( first ); // the last one: the reset runs, then Growth begins

		game.GameState.RoundNumber.ShouldBe( round + 1 );
		steps.ShouldBe( [SyncStep.Growth] );
		game.GameState.Phase.ShouldBe( Phase.Growth );
		menu.Kind.ShouldBe( MenuKind.Growth );
	}

	[Fact]
	public async Task ASpiritWithAReclaimPending_AnswersItInTimePasses_BeforeTheReset() {
		var (game, first, second) = NewGame();
		PowerCard played = second.Hand.First();
		await ReachTimePasses( game, () => PlayACardWithAReclaimPending( game, second, played ) );
		int round = game.GameState.RoundNumber;

		await game.AdvanceAsync( first ); // nothing to answer: done
		PendingMenu menu = await game.AdvanceAsync( second );

		menu.Kind.ShouldBe( MenuKind.TimePasses ); // it has something to answer
		game.Step.ShouldBe( SyncStep.TimePasses );
		game.GameState.RoundNumber.ShouldBe( round );
		second.InPlay.ShouldContain( played ); // the cards are still in play while it chooses

		Task<PendingMenu> chosen = game.ChooseAsync( second, 0 );
		new VirtualUser( second ).NextDecision.HasPrompt( "Reclaim 1 played card" ).Choose( played.Title );
		await chosen;

		second.Hand.ShouldContain( played ); // reclaimed instead of discarded
		second.DiscardPile.ShouldNotContain( played );
		second.InPlay.ShouldBeEmpty();
		game.GameState.RoundNumber.ShouldBe( round + 1 ); // the reset ran once
		game.Step.ShouldBe( SyncStep.Growth );
		game.GameState.TimePassesPromptsFor( second ).ShouldBeEmpty();
	}

	[Fact]
	public async Task TheTimePassesPrompt_CanBeAnsweredWithPicks_AsAClientThatBuildsActionsDoes() {
		var (game, first, second) = NewGame();
		PowerCard played = second.Hand.First();
		await ReachTimePasses( game, () => PlayACardWithAReclaimPending( game, second, played ) );
		await game.AdvanceAsync( first );
		(await game.AdvanceAsync( second )).Kind.ShouldBe( MenuKind.TimePasses );

		StepResult step = await game.StepAsync( second, MultiplayerGame.TimePassesAction, [] );
		step.Outcome.ShouldBe( StepOutcome.NeedsPick );
		step.Next!.Prompt.ShouldBe( "Reclaim 1 played card" );
		step.Next.Options.ShouldContain( ( (IOption)played ).Text, string.Join( "|", step.Next.Options ) );
		second.InPlay.Select( c => c.Title ).ShouldContain( played.Title ); // asking changed nothing (the cards are loaded again, so compare titles)

		SubmitResult submitted = await game.SubmitAsync( second, game.Version, MultiplayerGame.TimePassesAction, [( (IOption)played ).Text] );

		submitted.Outcome.ShouldBe( SubmitOutcome.Accepted );
		second.Hand.Select( c => c.Title ).ShouldContain( played.Title ); // reclaimed instead of discarded
		game.Step.ShouldBe( SyncStep.Growth ); // it was the last prompt: the reset ran and the next round began
	}

	[Fact]
	public async Task ASpiritThatDeclinesTheReclaim_DiscardsItsCardsAsUsual() {
		var (game, first, second) = NewGame();
		PowerCard played = second.Hand.First();
		await ReachTimePasses( game, () => PlayACardWithAReclaimPending( game, second, played ) );
		await game.AdvanceAsync( first );
		await game.AdvanceAsync( second );

		Task<PendingMenu> chosen = game.ChooseAsync( second, 0 );
		new VirtualUser( second ).NextDecision.HasPrompt( "Reclaim 1 played card" ).Choose( "Done" );
		await chosen;

		second.DiscardPile.ShouldContain( played );
		second.Hand.ShouldNotContain( played );
		game.Step.ShouldBe( SyncStep.Growth );
	}

	[Fact]
	public async Task APromptAddedAfterItsSpiritFinishedTimePasses_IsRefused_NotAskedOfASpiritThatIsNotAnswering() {
		var (game, first, second) = NewGame();
		await ReachTimePasses( game );
		await game.AdvanceAsync( second ); // done with TimePasses: it had nothing to answer
		PlayACardWithAReclaimPending( game, second, second.Hand.First() ); // too late

		await Should.ThrowAsync<InvalidOperationException>( () => game.AdvanceAsync( first ) ); // the last spirit would run the reset
	}

	#endregion Time Passes

	#region One spirit: the same experience as SoloGame

	static (MultiplayerGame game, Spirit spirit) NewOneSpiritGame() {
		GameState gs = new GameConfiguration().ConfigSpirits( VitalStrength.Name ).ConfigBoards( "A" ).BuildGame();
		return (new MultiplayerGame( gs ), gs.Spirits[0]);
	}

	/// <summary> Runs the call to the end, answering every prompt the spirit is asked with its first option; returns the prompts asked. </summary>
	static async Task<(PendingMenu menu, List<string> prompts)> AnswerPrompts( Task<PendingMenu> call, Spirit spirit ) {
		var prompts = new List<string>();
		while( !call.IsCompleted ) {
			if( spirit.Portal.WaitForNext( 50 ) ) {
				DecisionContext decision = new VirtualUser( spirit ).NextDecision;
				prompts.Add( decision.Format() );
				decision.ChooseFirst();
			}
		}
		return (await call, prompts);
	}

	/// <summary> Plays the spirit's choices (first option each time) from where it is until the next round's Growth. </summary>
	static async Task<HashSet<MenuKind>> PlayUntilTheNextRound( MultiplayerGame game, Spirit spirit, PendingMenu menu ) {
		var kinds = new HashSet<MenuKind>();
		int round = game.GameState.RoundNumber;
		while( game.GameState.RoundNumber == round ) {
			kinds.Add( menu.Kind );
			int index = menu.Kind is MenuKind.Fast or MenuKind.Slow ? MultiplayerGame.Done : 0;
			( menu, _ ) = await AnswerPrompts( game.ChooseAsync( spirit, index ), spirit );
		}
		kinds.Add( menu.Kind );
		return kinds;
	}

	[Fact]
	public async Task OneSpirit_PlaysARoundWithoutEverStoppingAtInvadersTimePassesOrWaiting() {
		var (game, spirit) = NewOneSpiritGame();
		game.SingleSpirit.ShouldBeTrue();

		PendingMenu menu = await game.AdvanceAsync( spirit ); // Init has nothing: straight to the first Growth menu
		menu.Kind.ShouldBe( MenuKind.Growth );
		HashSet<MenuKind> seen = await PlayUntilTheNextRound( game, spirit, menu );

		seen.Except( [MenuKind.Growth, MenuKind.PlayCards, MenuKind.Fast, MenuKind.Slow] ).ShouldBeEmpty(); // only the menus SoloGame has
		game.GameState.RoundNumber.ShouldBe( 2 ); // the Invader phase and Time Passes ran by themselves
		game.Step.ShouldBe( SyncStep.Growth );
		game.GameState.Phase.ShouldBe( Phase.Growth );
		game.NextInvaderAction.ShouldBeNull();
	}

	[Fact]
	public async Task OneSpirit_TheReclaimInsteadOfDiscardIsAskedInsideTimePasses_NotInAMenu() {
		var (game, spirit) = NewOneSpiritGame();
		PendingMenu menu = await game.AdvanceAsync( spirit );
		while( menu.Kind == MenuKind.Growth )
			( menu, _ ) = await AnswerPrompts( game.ChooseAsync( spirit, 0 ), spirit );
		menu.Kind.ShouldBe( MenuKind.PlayCards );
		( menu, _ ) = await AnswerPrompts( game.ChooseAsync( spirit, 0 ), spirit );
		PowerCard played = spirit.InPlay.FirstOrDefault() ?? spirit.Hand.First();
		PlayACardWithAReclaimPending( game, spirit, played );
		var prompts = new List<string>();

		int round = game.GameState.RoundNumber;
		while( game.GameState.RoundNumber == round ) {
			menu.Kind.ShouldBeOneOf( MenuKind.Fast, MenuKind.Slow );
			List<string> asked;
			( menu, asked ) = await AnswerPrompts( game.ChooseAsync( spirit, MultiplayerGame.Done ), spirit );
			prompts.AddRange( asked );
		}

		prompts.ShouldContain( p => p.Contains( "Reclaim 1 played card" ) );
		menu.Kind.ShouldBe( MenuKind.Growth );
		spirit.Hand.ShouldContain( played ); // reclaimed: the first option
	}

	#endregion One spirit: the same experience as SoloGame
}
