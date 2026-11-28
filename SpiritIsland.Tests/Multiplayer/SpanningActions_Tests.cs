using SpiritIsland.Multiplayer;
using SpiritIsland.NatureIncarnate;
using SpiritIsland.SinglePlayer;

namespace SpiritIsland.Tests.Multiplayer;

/// <summary>
/// An action that needs another spirit's decision (docs/multi-spirit/Current-Plan.md): it is undone at that decision and only its picks are
/// kept; the spirit that must decide answers a question on a side channel; the action runs again with the picks, until it is finished.
/// The test action is Boon of Resilient Power, where the target spirit decides where its Destroyed Presence goes and what card it gains.
/// </summary>
public class SpanningActions_Tests {

	internal static readonly GameBuilder Builder = new( new Basegame.GameComponentProvider(), new NatureIncarnate.GameComponentProvider() );

	internal const string BoonName = "Boon of Resilient Power";
	const string PlacePrompt = "Place 1 Destroyed Presence";

	internal static GameConfiguration TwoSpirits() => new GameConfiguration().ConfigSpirits( ToweringRootsOfTheJungle.Name, RiverSurges.Name ).ConfigBoards( "A", "B" );

	/// <summary> The first option of the spirit's next decisions is picked until its call is done, except where <paramref name="pick"/> says otherwise. </summary>
	static async Task<PendingMenu> Drive( MultiplayerGame game, Spirit spirit, Task<PendingMenu> call, Func<IDecision, IOption?>? pick = null ) {
		while( !call.IsCompleted ) {
			if( !spirit.Portal.WaitForNext( 50 ) ) continue;
			IDecision decision = spirit.Portal.Next!;
			spirit.Portal.Choose( decision, pick?.Invoke( decision ) ?? decision.Options[0] );
		}
		return await call;
	}

	internal static async Task<PendingMenu> ChooseFirst( MultiplayerGame game, Spirit spirit, int index = 0 )
		=> await Drive( game, spirit, game.ChooseAsync( spirit, index ) );

	/// <summary> Plays Init, Growth (actions then cards) and Fast for every spirit: the game is then in the Invader phase. </summary>
	internal static async Task ReachTheInvaderPhase( MultiplayerGame game ) {
		foreach( Spirit spirit in game.Spirits ) {
			PendingMenu menu = await game.AdvanceAsync( spirit );
			while( menu.Kind == MenuKind.Init )
				menu = await ChooseFirst( game, spirit );
		}
		foreach( Spirit spirit in game.Spirits ) {
			PendingMenu menu = await game.AdvanceAsync( spirit );
			while( menu.Kind == MenuKind.Growth )
				menu = await ChooseFirst( game, spirit );
			if( menu.Kind == MenuKind.PlayCards )
				await ChooseFirst( game, spirit );
		}
		foreach( Spirit spirit in game.Spirits ) {
			PendingMenu menu = await game.AdvanceAsync( spirit );
			if( menu.Kind == MenuKind.Fast )
				await game.ChooseAsync( spirit, MultiplayerGame.Done );
		}
		game.Step.ShouldBe( SyncStep.Invaders );
	}

	/// <summary> The Invader phase, then the game is in the Slow step. </summary>
	internal static async Task ReachTheSlowStep( MultiplayerGame game ) {
		await ReachTheInvaderPhase( game );
		PendingMenu invaders = await game.AdvanceAsync( game.Spirits[0] );
		while( invaders.Kind == MenuKind.Invaders )
			invaders = await ChooseFirst( game, game.Spirits[0] );
		game.Step.ShouldBe( SyncStep.Slow );
	}

	/// <summary> Towering Roots (seat 0) has Boon of Resilient Power to use, River Surges (seat 1) has a Destroyed Presence to add. </summary>
	internal static async Task<(MultiplayerGame game, Spirit roots, Spirit river, int boon)> AtTheBoon() {
		MultiplayerGame game = new( Builder.BuildGame( TwoSpirits() ) );
		await ReachTheSlowStep( game );
		Spirit roots = game.Spirits[0], river = game.Spirits[1];
		var card = PowerCard.ForDecorated( BoonOfResilientPower.ActAsync );
		roots.Hand.Add( card );
		roots.Energy = 5;
		roots.PlayCard( card );
		river.Presence.Destroyed.Count = 1;
		PendingMenu menu = await game.AdvanceAsync( roots );
		menu.Kind.ShouldBe( MenuKind.Slow );
		int boon = Array.FindIndex( menu.Options, o => o.Title == BoonName );
		boon.ShouldBeGreaterThanOrEqualTo( 0 );
		return (game, roots, river, boon);
	}

	/// <summary> Starts the Boon, aiming it at River Surges. </summary>
	static Task<PendingMenu> PlayTheBoonOnRiver( MultiplayerGame game, Spirit roots, Spirit river, int boon )
		=> Drive( game, roots, game.ChooseAsync( roots, boon ), d => d.Options.FirstOrDefault( o => o.Text.Contains( river.SpiritName ) ) );

	[Fact]
	public async Task AnActionThatReachesAnotherSpiritsDecision_IsUndone_AndTheOwnerWaitsForThatSpirit() {
		var (game, roots, river, boon) = await AtTheBoon();
		int destroyedBefore = river.Presence.Destroyed.Count;

		PendingMenu menu = await PlayTheBoonOnRiver( game, roots, river, boon );

		menu.Kind.ShouldBe( MenuKind.Waiting );
		menu.WaitingOn.ShouldBe( [1] );
		river.Presence.Destroyed.Count.ShouldBe( destroyedBefore ); // nothing was applied
		game.QuestionsFor( roots ).ShouldBeEmpty();
		PendingQuestion question = game.QuestionsFor( river ).ShouldHaveSingleItem();
		question.OwnerSeat.ShouldBe( 0 );
		question.Seat.ShouldBe( 1 );
		question.ActionTitle.ShouldBe( BoonName );
		question.Prompt.ShouldContain( PlacePrompt );
		( await game.AdvanceAsync( roots ) ).Kind.ShouldBe( MenuKind.Waiting ); // and stays so
	}

	[Fact]
	public async Task TheSpiritThatMustDecide_AnswersEachQuestion_AndTheActionIsCommittedWhenItIsFinished() {
		var (game, roots, river, boon) = await AtTheBoon();
		int hand = river.Hand.Count;
		await PlayTheBoonOnRiver( game, roots, river, boon );
		int version = game.Version;

		int answers = 0;
		while( game.QuestionsFor( river ) is [var question, ..] && answers++ < 6 )
			await game.AnswerAsync( river, question.Id, 0 );

		river.Presence.Destroyed.Count.ShouldBe( 0 ); // the Destroyed Presence was added
		river.Hand.Count.ShouldBe( hand + 1 ); // and the card gained
		game.Version.ShouldBeGreaterThan( version );
		game.QuestionsFor( river ).ShouldBeEmpty();
		PendingMenu after = await game.AdvanceAsync( roots );
		after.Kind.ShouldNotBe( MenuKind.Waiting ); // the owner is free again,
		after.Options.ShouldNotContain( o => o.Title == BoonName ); // and the Boon is used
		answers.ShouldBeGreaterThanOrEqualTo( 2 ); // (where to put the presence, and which card)
	}

	[Fact]
	public async Task ASpiritThatWasDone_IsReopenedToAnswer_AndIsDoneAgainAfterwards() {
		var (game, roots, river, boon) = await AtTheBoon();
		if( ( await game.AdvanceAsync( river ) ).Kind == MenuKind.Slow ) // (with nothing to do it is done already)
			await game.ChooseAsync( river, MultiplayerGame.Done );
		game.Lockstep.IsDone( 1 ).ShouldBeTrue();

		await PlayTheBoonOnRiver( game, roots, river, boon );

		game.Lockstep.IsDone( 1 ).ShouldBeFalse(); // the step cannot end while the Boon waits for it
		int answers = 0;
		while( game.QuestionsFor( river ) is [var question, ..] && answers++ < 6 )
			await game.AnswerAsync( river, question.Id, 0 );
		game.Lockstep.IsDone( 1 ).ShouldBeTrue();
	}

	[Fact]
	public async Task APickThatIsNotOfferedAnyMore_StartsTheActionOver() {
		var (game, roots, river, boon) = await AtTheBoon();
		await PlayTheBoonOnRiver( game, roots, river, boon );
		PendingQuestion question = game.QuestionsFor( river ).Single();
		river.Presence.Destroyed.Count = 0; // something else happened meanwhile: nothing to add any more

		PendingMenu menu = await game.AnswerAsync( river, question.Id, 0 );

		game.QuestionsFor( river ).ShouldBeEmpty();
		( await game.AdvanceAsync( roots ) ).Options.ShouldContain( o => o.Title == BoonName ); // it is there to be started again
		menu.Kind.ShouldNotBe( MenuKind.GameOver );
	}

	[Fact]
	public async Task ASpiritThatDoesNotAnswerForTwoMinutes_MayBeAnsweredForByTheOwner() {
		var (game, roots, river, boon) = await AtTheBoon();
		DateTimeOffset now = DateTimeOffset.UtcNow;
		game.Clock = () => now;
		await PlayTheBoonOnRiver( game, roots, river, boon );
		PendingQuestion question = game.QuestionsFor( river ).Single();

		game.QuestionsFor( roots ).ShouldBeEmpty();
		await Should.ThrowAsync<InvalidOperationException>( () => game.AnswerAsync( roots, question.Id, 0 ) );

		now += TimeSpan.FromMinutes( 2 );
		PendingQuestion forOwner = game.QuestionsFor( roots ).ShouldHaveSingleItem();
		forOwner.CanBeAnsweredByOwner.ShouldBeTrue();
		forOwner.Options.ShouldBe( question.Options ); // the owner sees the absent spirit's options
		await game.AnswerAsync( roots, forOwner.Id, 0 );

		game.QuestionsFor( river ).ShouldNotContain( q => q.Prompt == question.Prompt ); // it moved on
	}

	[Fact]
	public async Task AGameSavedWhileAnActionWaits_KeepsTheQuestion() {
		var (game, roots, river, boon) = await AtTheBoon();
		await PlayTheBoonOnRiver( game, roots, river, boon );
		PendingQuestion question = game.QuestionsFor( river ).Single();
		GameConfiguration cfg = TwoSpirits();
		JsonObject saved = await Task.Run( () => { ActionScope.Initialize( game.GameState.RootScope ); return game.Save(); } );

		JsonObject file = MultiplayerGameFile.ToJson( cfg, saved );
		MultiplayerGame resumed = await Task.Run( () => MultiplayerGameFile.FromJson( JsonNode.Parse( file.ToJsonString() )!.AsObject(), Builder ).Game );

		PendingQuestion again = resumed.QuestionsFor( resumed.Spirits[1] ).ShouldHaveSingleItem();
		again.Prompt.ShouldBe( question.Prompt );
		again.Options.ShouldBe( question.Options );
		( await resumed.AdvanceAsync( resumed.Spirits[0] ) ).Kind.ShouldBe( MenuKind.Waiting );
		int answers = 0;
		while( resumed.QuestionsFor( resumed.Spirits[1] ) is [var next, ..] && answers++ < 6 )
			await resumed.AnswerAsync( resumed.Spirits[1], next.Id, 0 );
		resumed.Spirits[1].Presence.Destroyed.Count.ShouldBe( 0 );
	}

	[Fact]
	public async Task ATargetPickedWithTheAction_IsKeptWhileItWaits_AndAfterASaveAndLoad() {
		var (game, roots, river, boon) = await AtTheBoon();
		roots.CombineActionsAndTargets = true; // the action and its target are one pick
		PendingMenu menu = await Drive( game, roots, game.ChooseAsync( roots, boon, river ) );

		menu.Kind.ShouldBe( MenuKind.Waiting ); // it was not asked for a target again
		PendingQuestion question = game.QuestionsFor( river ).ShouldHaveSingleItem();
		GameConfiguration cfg = TwoSpirits();
		JsonObject saved = await Task.Run( () => { ActionScope.Initialize( game.GameState.RootScope ); return game.Save(); } );
		JsonObject file = MultiplayerGameFile.ToJson( cfg, saved );
		MultiplayerGame resumed = await Task.Run( () => MultiplayerGameFile.FromJson( JsonNode.Parse( file.ToJsonString() )!.AsObject(), Builder ).Game );
		resumed.Spirits[0].CombineActionsAndTargets = true; // (a setting of the player, not part of the game)

		resumed.QuestionsFor( resumed.Spirits[1] ).ShouldHaveSingleItem().Prompt.ShouldBe( question.Prompt );
		int answers = 0;
		while( resumed.QuestionsFor( resumed.Spirits[1] ) is [var next, ..] && answers++ < 6 )
			await resumed.AnswerAsync( resumed.Spirits[1], next.Id, 0 );

		resumed.Spirits[1].Presence.Destroyed.Count.ShouldBe( 0 ); // it finished with the same target
		resumed.QuestionsFor( resumed.Spirits[0] ).ShouldBeEmpty(); // and the owner was never asked for it
	}

	#region Telling the driver

	[Fact]
	public async Task WhenAnActionAsksAnotherSpirit_BothSeatsAreToldToLookAgain_AndTheOwnerIsToldWhenItFinishes() {
		var (game, roots, river, boon) = await AtTheBoon();
		var told = new List<int>();
		game.QuestionsChanged += seat => told.Add( seat );

		await PlayTheBoonOnRiver( game, roots, river, boon );

		told.ShouldBe( [1, 0] ); // the spirit that is asked, and the owner (its menu is now Waiting)
		told.Clear();
		int answers = 0;
		while( game.QuestionsFor( river ) is [var question, ..] && answers++ < 6 )
			await game.AnswerAsync( river, question.Id, 0 );
		told.Last().ShouldBe( 0 ); // the last thing told: the owner, whose action is finished
		game.QuestionsFor( river ).ShouldBeEmpty();
	}

	[Fact]
	public async Task WhenAPickIsNotOfferedAnyMore_TheOwnerIsToldWhyTheActionStartedOver() {
		var (game, roots, river, boon) = await AtTheBoon();
		var dropped = new List<(int seat, string why)>();
		game.ActionDropped += ( seat, why ) => dropped.Add( (seat, why) );
		await PlayTheBoonOnRiver( game, roots, river, boon );
		PendingQuestion question = game.QuestionsFor( river ).Single();
		river.Presence.Destroyed.Count = 0; // nothing to add any more

		await game.AnswerAsync( river, question.Id, 0 );

		var (seat, why) = dropped.ShouldHaveSingleItem();
		seat.ShouldBe( 0 );
		why.ShouldContain( "not offered" ); // the pick that no longer fits
	}

	#endregion Telling the driver

	#region Invader phase

	/// <summary> Runs the Invader actions up to the first one on a land, and puts a skip (as Infestation of Venomous Spiders leaves) made by seat 1 on that land. </summary>
	static async Task<(MultiplayerGame game, SkipAnyInvaderAction skip, Space land, string label)> AtALandWithASkipOfTheSecondSpirit() {
		MultiplayerGame game = new( Builder.BuildGame( new GameConfiguration { ShuffleNumber = 7 }.ConfigSpirits( VitalStrength.Name, RiverSurges.Name ).ConfigBoards( "A", "B" ) ) );
		await ReachTheInvaderPhase( game );
		PendingMenu menu = await game.AdvanceAsync( game.Spirits[0] );
		while( menu.Kind == MenuKind.Invaders && game.NextInvaderAction!.Gate == "Fear" )
			menu = await ChooseFirst( game, game.Spirits[0] );
		menu.Kind.ShouldBe( MenuKind.Invaders );
		string label = game.NextInvaderAction!.Label; // for example "Explore: A3"
		string landLabel = label[( label.IndexOf( ": " ) + 2 )..];
		var skip = new SkipAnyInvaderAction( "Venomous Spiders", game.Spirits[1] );
		Space land = await Task.Run( () => {
			ActionScope.Initialize( game.GameState.RootScope );
			Space s = game.GameState.Island.Boards.SelectMany( bd => bd.Spaces.ScopeTokens() ).First( sp => sp.SpaceSpec.Label == landLabel );
			s.AddDefaultAsync( Human.Explorer, 1, AddReason.Added ).GetAwaiter().GetResult(); // (a land with no Invaders has nothing to build, so nothing to stop)
			s.Init( Token.Disease, 0 ); // (Disease stops a Build too, and is used first because it is cheaper)
			s.Adjust( skip, 1 );
			return s;
		} );
		return (game, skip, land, label);
	}

	/// <summary> The skips on the land of an action such as "Build: A2", found again in the game as it is now (a rolled back game has new token objects). </summary>
	static Task<int> SkipsLeft( MultiplayerGame game, string actionLabel ) => Task.Run( () => {
		ActionScope.Initialize( game.GameState.RootScope );
		string landLabel = actionLabel[( actionLabel.IndexOf( ": " ) + 2 )..];
		Space space = game.GameState.Island.Boards.SelectMany( bd => bd.Spaces.ScopeTokens() ).First( sp => sp.SpaceSpec.Label == landLabel );
		return space.OfType<SkipAnyInvaderAction>().Sum( k => space[k] );
	} );

	[Fact]
	public async Task AnInvaderActionThatReachesAnotherSpiritsDecision_IsUndone_AndThatSpiritIsAskedOnItsSideChannel() {
		var (game, skip, land, label) = await AtALandWithASkipOfTheSecondSpirit();
		Spirit first = game.Spirits[0], second = game.Spirits[1];

		PendingMenu menu = await ChooseFirst( game, first ); // seat 0 starts the action

		menu.Kind.ShouldBe( MenuKind.Waiting );
		menu.WaitingOn.ShouldBe( [1] );
		PendingQuestion question = game.QuestionsFor( second ).ShouldHaveSingleItem();
		question.OwnerSeat.ShouldBe( 0 );
		question.ActionTitle.ShouldBe( label );
		question.Prompt.ShouldContain( "Venomous Spiders - Stop" );
		( await SkipsLeft( game, label ) ).ShouldBe( 1 ); // nothing was applied
		game.NextInvaderAction.ShouldBeNull(); // (the action is waiting, not running)
		( await game.AdvanceAsync( first ) ).Kind.ShouldBe( MenuKind.Waiting );
	}

	[Theory]
	[InlineData( 0, 0 )] // "Yes, Stop ...": the skip is used up
	[InlineData( 1, 1 )] // "No thank you.": it stays for another time
	public async Task WhenTheSecondSpiritAnswers_TheInvaderActionIsRunAgainWithThePicks_AndFinished( int option, int skipsLeft ) {
		var (game, skip, land, label) = await AtALandWithASkipOfTheSecondSpirit();
		Spirit first = game.Spirits[0], second = game.Spirits[1];
		await ChooseFirst( game, first );
		PendingQuestion question = game.QuestionsFor( second ).Single();
		question.Options[option].ShouldBe( option == 0 ? question.Options.First( o => o.StartsWith( "Yes" ) ) : question.Options.First( o => o.StartsWith( "No" ) ) );

		await game.AnswerAsync( second, question.Id, option );

		game.QuestionsFor( second ).ShouldBeEmpty();
		( await SkipsLeft( game, label ) ).ShouldBe( skipsLeft );
		PendingMenu next = await game.AdvanceAsync( first );
		next.Kind.ShouldBeOneOf( MenuKind.Invaders, MenuKind.Waiting ); // it carries on with the next action (or the phase is over)
		if( next.Kind == MenuKind.Invaders )
			game.NextInvaderAction!.Label.ShouldNotBe( label );
	}

	#endregion Invader phase
}
