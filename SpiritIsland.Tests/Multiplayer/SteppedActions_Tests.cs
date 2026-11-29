using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;

namespace SpiritIsland.Tests.Multiplayer;

/// <summary>
/// Stepwise replay (docs/multi-player/plan.md): a client builds the picks of a whole action and the game replays them from the start on its
/// newest state. <see cref="MultiplayerGame.StepAsync"/> says what the picks need next without applying anything, and
/// <see cref="MultiplayerGame.SubmitAsync"/> commits them, or says which pick no longer fits. The test action is Boon of Resilient Power.
/// </summary>
public class SteppedActions_Tests {

	static async Task<JsonObject> Save( MultiplayerGame game ) => await Task.Run( () => {
		ActionScope.Initialize( game.GameState.RootScope );
		return game.Save();
	} );

	/// <summary> The game is as it was (compared by structure: the order of the keys in the text of a save can change after a rollback). </summary>
	static async Task ShouldBeTheSameGame( JsonObject before, MultiplayerGame game ) =>
		SoloParity_Tests.FirstDifference( before.ToJsonString(), ( await Save( game ) ).ToJsonString() ).ShouldBe( "(no difference by path)" );

	/// <summary>
	/// Builds the picks of the action one at a time, as a client does: asks what is needed next and picks the first option (or
	/// <paramref name="firstPick"/> for the first decision), until the picks complete the action.
	/// </summary>
	static async Task<List<string>> BuildPicks( MultiplayerGame game, Spirit spirit, string action, string? firstPick = null ) {
		var picks = new List<string>();
		for( int i = 0; i < 20; ++i ) {
			StepResult step = await game.StepAsync( spirit, action, picks );
			if( step.Outcome == StepOutcome.Complete ) return picks;
			step.Outcome.ShouldBe( StepOutcome.NeedsPick, step.Why );
			step.Next!.Seat.ShouldBe( Array.IndexOf( game.Spirits, spirit ), "the action asked another spirit" );
			picks.Add( picks.Count == 0 && firstPick is not null ? firstPick : step.Next.Options[0] );
		}
		throw new InvalidOperationException( "the action asked for more than 20 picks" );
	}

	[Fact]
	public async Task StepAsync_WalksTheActionOnePickAtATime_AndChangesNothing() {
		var (game, roots, _, _) = await SpanningActions_Tests.AtTheBoon();
		JsonObject before = await Save( game );
		int version = game.Version;

		StepResult first = await game.StepAsync( roots, SpanningActions_Tests.BoonName, [] );

		first.Outcome.ShouldBe( StepOutcome.NeedsPick );
		first.Next!.Seat.ShouldBe( 0 );
		first.Next.Prompt.ShouldContain( "Target Spirit" );
		first.Next.Options.ShouldContain( roots.SpiritName );
		List<string> picks = await BuildPicks( game, roots, SpanningActions_Tests.BoonName, roots.SpiritName ); // aimed at itself: all the decisions are its own
		picks[0].ShouldBe( roots.SpiritName );
		picks.Count.ShouldBeGreaterThan( 1 ); // it draws a Major Power and forgets a card
		game.Version.ShouldBe( version );
		await ShouldBeTheSameGame( before, game ); // nothing was applied by any of the steps
	}

	[Fact]
	public async Task StepAsync_SaysThatTheActionWaitsForAnotherSpirit_WhenItReachesItsDecision() {
		var (game, roots, river, _) = await SpanningActions_Tests.AtTheBoon();

		StepResult step = await game.StepAsync( roots, SpanningActions_Tests.BoonName, [river.SpiritName] );

		step.Outcome.ShouldBe( StepOutcome.NeedsPick );
		step.Next!.Seat.ShouldBe( 1 ); // not the player's own pick to make
		step.Next.Prompt.ShouldContain( "Place 1 Destroyed Presence" );
		game.QuestionsFor( river ).ShouldBeEmpty(); // a step asks nobody
	}

	[Fact]
	public async Task ThePowersOfAMenu_CanBeOfferedWithTheirTargets_AndChosenTogetherWithOne() {
		var (game, roots, river, _) = await SpanningActions_Tests.AtTheBoon();
		PendingMenu menu = await game.AdvanceAsync( roots );

		IOption[] combined = await game.CombinedMenuAsync( roots, menu );

		// Boon of Resilient Power targets a spirit: it is offered once for each spirit it could target
		TargetedAction[] boons = [.. combined.OfType<TargetedAction>().Where( t => t.Action.Title == SpanningActions_Tests.BoonName )];
		boons.Select( t => t.Target.Text ).ShouldContain( river.SpiritName );
		boons.Select( t => t.Target.Text ).ShouldContain( roots.SpiritName );

		// chosen with its target, the action does not ask for it: the first decision is the next one (River's, who has to place the presence)
		StepResult step = await game.StepAsync( roots, SpanningActions_Tests.BoonName, [], target: river.SpiritName );
		step.Outcome.ShouldBe( StepOutcome.NeedsPick );
		step.Next!.Seat.ShouldBe( 1 );
		step.Next.Prompt.ShouldContain( "Place 1 Destroyed Presence" );
		// the same as giving the target as the first pick
		StepResult asPick = await game.StepAsync( roots, SpanningActions_Tests.BoonName, [river.SpiritName] );
		asPick.Next!.Prompt.ShouldBe( step.Next.Prompt );

		SubmitResult submitted = await game.SubmitAsync( roots, game.Version, SpanningActions_Tests.BoonName, [], target: river.SpiritName );
		submitted.Outcome.ShouldBe( SubmitOutcome.WaitingForAnotherSpirit );
	}

	[Fact]
	public async Task ATargetThatIsNotThere_IsRejected() {
		var (game, roots, _, _) = await SpanningActions_Tests.AtTheBoon();

		SubmitResult result = await game.SubmitAsync( roots, game.Version, SpanningActions_Tests.BoonName, [], target: "No Such Spirit" );

		result.Outcome.ShouldBe( SubmitOutcome.Rejected );
	}

	[Fact]
	public async Task StepAsync_NamesThePickThatDoesNotFit_AndAnActionThatIsNotThere() {
		var (game, roots, _, _) = await SpanningActions_Tests.AtTheBoon();

		StepResult bad = await game.StepAsync( roots, SpanningActions_Tests.BoonName, ["No Such Spirit"] );
		StepResult missing = await game.StepAsync( roots, "No Such Power", [] );

		bad.Outcome.ShouldBe( StepOutcome.Invalid );
		bad.BadPick.ShouldBe( 0 );
		bad.Why!.ShouldContain( "No Such Spirit" );
		missing.Outcome.ShouldBe( StepOutcome.Invalid );
		missing.BadPick.ShouldBeNull(); // no pick is to blame
	}

	[Fact]
	public async Task SubmitAsync_CommitsTheActionBuiltFromPicks() {
		var (game, roots, _, _) = await SpanningActions_Tests.AtTheBoon();
		List<string> picks = await BuildPicks( game, roots, SpanningActions_Tests.BoonName, roots.SpiritName );
		int version = game.Version;

		SubmitResult result = await game.SubmitAsync( roots, version, SpanningActions_Tests.BoonName, picks );

		result.Outcome.ShouldBe( SubmitOutcome.Accepted );
		result.Version.ShouldBeGreaterThan( version );
		game.Version.ShouldBe( result.Version );
		result.Menu.ShouldNotBeNull(); // what the spirit does next
		game.CommittedSince( version ).ShouldNotBeEmpty();
		game.CommittedSince( version ).First().Seat.ShouldBe( 0 );
		( await game.StepAsync( roots, SpanningActions_Tests.BoonName, picks ) ).Outcome.ShouldBe( StepOutcome.Invalid ); // it is used up
	}

	[Fact]
	public async Task SubmitAsync_StillCommits_WhenAnotherSpiritCommittedSinceThePicksWereBuilt() {
		// (optimistic: the picks are matched again by their text on the newest state)
		var (game, roots, river, _) = await SpanningActions_Tests.AtTheBoon();
		List<string> picks = await BuildPicks( game, roots, SpanningActions_Tests.BoonName, roots.SpiritName );
		int builtAt = game.Version;
		await game.AdvanceAsync( river ); // the other spirit has nothing to do, so this commits "done"
		game.Version.ShouldBeGreaterThan( builtAt );

		SubmitResult result = await game.SubmitAsync( roots, builtAt, SpanningActions_Tests.BoonName, picks );

		result.Outcome.ShouldBe( SubmitOutcome.Accepted );
	}

	[Fact]
	public async Task SubmitAsync_RejectsAPickThatNoLongerFits_AppliesNothing_AndSaysWhatOthersDidSince() {
		var (game, roots, river, _) = await SpanningActions_Tests.AtTheBoon();
		roots.Presence.Destroyed.Count = 1; // so there is a land to pick for it
		List<string> picks = await BuildPicks( game, roots, SpanningActions_Tests.BoonName, roots.SpiritName );
		int builtAt = game.Version;
		await game.AdvanceAsync( river ); // another spirit commits meanwhile
		roots.Presence.Destroyed.Count = 0; // and what the picks relied on is gone: there is nothing to add now, so the land is not offered
		JsonObject before = await Save( game );
		int version = game.Version;

		SubmitResult result = await game.SubmitAsync( roots, builtAt, SpanningActions_Tests.BoonName, picks );

		result.Outcome.ShouldBe( SubmitOutcome.Rejected );
		result.BadPick.ShouldBe( 1 ); // the land
		result.Why!.ShouldContain( picks[1] );
		result.Since!.ShouldNotBeEmpty();
		result.Since!.ShouldAllBe( c => builtAt < c.Version && c.Seat == 1 ); // what the other spirit committed
		game.Version.ShouldBe( version );
		await ShouldBeTheSameGame( before, game ); // the game is as it was
		game.QuestionsFor( river ).ShouldBeEmpty();
	}

	[Fact]
	public async Task SubmitAsync_RejectsAPickThatTheActionDoesNotAskFor() {
		var (game, roots, _, _) = await SpanningActions_Tests.AtTheBoon();
		List<string> picks = await BuildPicks( game, roots, SpanningActions_Tests.BoonName, roots.SpiritName );
		picks.Add( "One Too Many" );
		JsonObject before = await Save( game );

		SubmitResult result = await game.SubmitAsync( roots, game.Version, SpanningActions_Tests.BoonName, picks );

		result.Outcome.ShouldBe( SubmitOutcome.Rejected );
		result.BadPick.ShouldBe( picks.Count - 1 );
		await ShouldBeTheSameGame( before, game );
	}

	[Fact]
	public async Task SubmitAsync_WithPicksThatRunOut_AppliesAndKeepsNothing() {
		var (game, roots, _, _) = await SpanningActions_Tests.AtTheBoon();
		JsonObject before = await Save( game );

		SubmitResult result = await game.SubmitAsync( roots, game.Version, SpanningActions_Tests.BoonName, [] );

		result.Outcome.ShouldBe( SubmitOutcome.Incomplete );
		result.Next!.Seat.ShouldBe( 0 );
		result.Next.Prompt.ShouldContain( "Target Spirit" );
		await ShouldBeTheSameGame( before, game );
		game.QuestionsFor( roots ).ShouldBeEmpty(); // (the client keeps its picks, not the game)
	}

	[Fact]
	public async Task SubmitAsync_WhenTheActionReachesAnotherSpiritsDecision_KeepsThePicksAndWaitsForThatSpirit() {
		var (game, roots, river, _) = await SpanningActions_Tests.AtTheBoon();

		SubmitResult result = await game.SubmitAsync( roots, game.Version, SpanningActions_Tests.BoonName, [river.SpiritName] );

		result.Outcome.ShouldBe( SubmitOutcome.WaitingForAnotherSpirit );
		result.Next!.Seat.ShouldBe( 1 );
		result.Menu!.Kind.ShouldBe( MenuKind.Waiting );
		PendingQuestion question = game.QuestionsFor( river ).ShouldHaveSingleItem(); // the other spirit answers on its side channel, as for any action that spans spirits
		question.ActionTitle.ShouldBe( SpanningActions_Tests.BoonName );
		int answers = 0;
		while( game.QuestionsFor( river ) is [var next, ..] && answers++ < 6 )
			await game.AnswerAsync( river, next.Id, 0 );
		river.Presence.Destroyed.Count.ShouldBe( 0 ); // and it finished
		( await game.SubmitAsync( roots, game.Version, SpanningActions_Tests.BoonName, [river.SpiritName] ) ).Outcome.ShouldBe( SubmitOutcome.Rejected ); // used up
	}

	[Fact]
	public async Task SubmitAsync_RefusesASecondActionWhileOneWaitsForAnotherSpirit() {
		var (game, roots, river, _) = await SpanningActions_Tests.AtTheBoon();
		await game.SubmitAsync( roots, game.Version, SpanningActions_Tests.BoonName, [river.SpiritName] );

		SubmitResult again = await game.SubmitAsync( roots, game.Version, SpanningActions_Tests.BoonName, [roots.SpiritName] );

		again.Outcome.ShouldBe( SubmitOutcome.Rejected );
		again.Why!.ShouldContain( "waiting" );
	}

	[Fact]
	public async Task SubmitAsync_EndsTheFastOrSlowStep_WhenTheActionIsDone() {
		var (game, roots, _, _) = await SpanningActions_Tests.AtTheBoon();

		SubmitResult result = await game.SubmitAsync( roots, game.Version, MultiplayerGame.DoneAction, [] );

		result.Outcome.ShouldBe( SubmitOutcome.Accepted );
		game.Lockstep.IsDone( 0 ).ShouldBeTrue();
	}

	[Fact]
	public async Task GrowthActionsAndPlayingTheCards_AreBuiltAndSubmittedLikeAnyOther() {
		MultiplayerGame game = new( SpanningActions_Tests.Builder.BuildGame( SpanningActions_Tests.TwoSpirits() ) );
		Spirit roots = game.Spirits[0];
		foreach( Spirit spirit in game.Spirits ) {
			PendingMenu init = await game.AdvanceAsync( spirit );
			while( init.Kind == MenuKind.Init )
				init = await SpanningActions_Tests.ChooseFirst( game, spirit );
		}

		// a Growth action: the first one that needs no pick of its own
		PendingMenu menu = await game.AdvanceAsync( roots );
		menu.Kind.ShouldBe( MenuKind.Growth );
		string? simple = null;
		foreach( IActionFactory option in menu.Options )
			if( simple is null && ( await game.StepAsync( roots, option.Title, [] ) ).Outcome == StepOutcome.Complete )
				simple = option.Title;
		if( simple is null ) { // every one asks for a pick: build it
			simple = menu.Options[0].Title;
		}
		List<string> picks = await BuildPicks( game, roots, simple );
		int version = game.Version;

		SubmitResult growth = await game.SubmitAsync( roots, version, simple, picks );

		growth.Outcome.ShouldBe( SubmitOutcome.Accepted );
		game.Version.ShouldBeGreaterThan( version );

		// play the cards: carry on through the Growth actions until the cards are next
		PendingMenu next = growth.Menu!;
		while( next.Kind == MenuKind.Growth )
			next = await SpanningActions_Tests.ChooseFirst( game, roots );
		next.Kind.ShouldBe( MenuKind.PlayCards );
		StepResult playing = await game.StepAsync( roots, MultiplayerGame.PlayCardsAction, ["Done"] ); // "Done" is the last prompt's way out
		playing.Outcome.ShouldBe( StepOutcome.Complete );
		SubmitResult cards = await game.SubmitAsync( roots, game.Version, MultiplayerGame.PlayCardsAction, ["Done"] );
		cards.Outcome.ShouldBe( SubmitOutcome.Accepted );
		game.Lockstep.IsDone( 0 ).ShouldBeTrue(); // playing the cards ends its Growth
	}

	[Fact]
	public async Task AnActionOfTheInvaderPhase_CanBeSubmittedBySeat0() {
		MultiplayerGame game = new( SpanningActions_Tests.Builder.BuildGame( SpanningActions_Tests.TwoSpirits() ) );
		await SpanningActions_Tests.ReachTheInvaderPhase( game );
		Spirit first = game.Spirits[0];
		( await game.AdvanceAsync( first ) ).Kind.ShouldBe( MenuKind.Invaders );
		string label = game.NextInvaderAction!.Label;
		int version = game.Version;

		SubmitResult result = await game.SubmitAsync( first, version, label, [] );

		result.Outcome.ShouldBe( SubmitOutcome.Accepted );
		game.Version.ShouldBeGreaterThan( version );
		game.NextInvaderAction?.Label.ShouldNotBe( label );
		( await game.SubmitAsync( game.Spirits[1], game.Version, label, [] ) ).Outcome.ShouldBe( SubmitOutcome.Rejected ); // not the other spirit's to play
	}
}
