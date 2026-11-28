using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;

namespace SpiritIsland.Tests.Multiplayer;

/// <summary>
/// MultiplayerGame.Save/Load carry the whole game plus the multiplayer state, so a game can be suspended between calls and resumed on a
/// freshly built game; and a prompt that is not answered in time undoes the commit it belongs to (PromptTimeout, MenuKind.Suspended).
/// </summary>
public class MultiplayerGame_SaveLoad_Tests {

	static GameConfiguration TwoSpirits() => new GameConfiguration().ConfigSpirits( VitalStrength.Name, RiverSurges.Name ).ConfigBoards( "A", "B" );
	static GameConfiguration OneSpirit() => new GameConfiguration().ConfigSpirits( VitalStrength.Name ).ConfigBoards( "A" );

	static MultiplayerGame NewGame( GameConfiguration cfg ) => new( cfg.BuildGame() );

	/// <summary> The save, on a context of its own (the ambient ActionScope belongs to whichever game last initialized it). </summary>
	static Task<JsonObject> Save( MultiplayerGame game ) => Task.Run( () => {
		ActionScope.Initialize( game.GameState.RootScope );
		return game.Save();
	} );

	/// <summary> A freshly built game with the save loaded, as if the process had restarted and read the file. </summary>
	static async Task<MultiplayerGame> Resume( GameConfiguration cfg, JsonObject save ) {
		JsonObject file = MultiplayerGameFile.ToJson( cfg, save );
		JsonObject throughText = JsonNode.Parse( file.ToJsonString() )!.AsObject();
		return await Task.Run( () => MultiplayerGameFile.FromJson( throughText, TestGames.GameBuilder ).Game );
	}

	/// <summary> Picks the first option of the menu and answers each sub-decision with its first option, until the call is done. </summary>
	static async Task<PendingMenu> ChooseFirst( MultiplayerGame game, Spirit spirit, int index = 0 ) {
		Task<PendingMenu> chosen = game.ChooseAsync( spirit, index );
		while( !chosen.IsCompleted ) {
			if( spirit.Portal.WaitForNext( 50 ) )
				new VirtualUser( spirit ).NextDecision.ChooseFirst();
		}
		return await chosen;
	}

	/// <summary> Plays Init, Growth (actions then cards) and Fast for every spirit, in seat order: the game is then in the Invader phase. </summary>
	static async Task ReachTheInvaderPhase( MultiplayerGame game ) {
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

	/// <summary> Seat 0 runs the actions of the Invader phase (answering any prompt with its first option) until <paramref name="actions"/> have run, or the phase ends. </summary>
	static async Task RunInvaderActions( MultiplayerGame game, int actions = int.MaxValue ) {
		PendingMenu menu = await game.AdvanceAsync( game.Spirits[0] );
		for( int i = 0; i < actions && menu.Kind == MenuKind.Invaders; ++i )
			menu = await ChooseFirst( game, game.Spirits[0] );
	}

	[Fact]
	public async Task SaveThenLoad_OnAFreshGame_RestoresTheStepTheDoneFlagsAndTheMenus() {
		GameConfiguration cfg = TwoSpirits();
		MultiplayerGame original = NewGame( cfg );
		Spirit first = original.Spirits[0];
		await original.AdvanceAsync( first ); // done with Init; the other spirit is not
		JsonObject saved = await Save( original );

		MultiplayerGame resumed = await Resume( cfg, saved );

		resumed.Step.ShouldBe( SyncStep.Init );
		resumed.Lockstep.IsDone( 0 ).ShouldBeTrue();
		resumed.Lockstep.IsDone( 1 ).ShouldBeFalse();
		resumed.Version.ShouldBe( original.Version );
		( await resumed.AdvanceAsync( resumed.Spirits[0] ) ).Kind.ShouldBe( MenuKind.Waiting );
		( await resumed.AdvanceAsync( resumed.Spirits[1] ) ).Kind.ShouldBe( MenuKind.Growth ); // the last one is done: Growth begins
		( await Save( resumed ) ).ToJsonString().ShouldNotBe( saved.ToJsonString() ); // and it moved on
	}

	[Fact]
	public async Task AGameSavedAndLoaded_PlaysOnIdenticallyToTheUninterruptedGame() {
		GameConfiguration cfg = TwoSpirits();
		MultiplayerGame uninterrupted = NewGame( cfg );
		await ReachTheInvaderPhase( uninterrupted );
		JsonObject suspendedAt = await Save( uninterrupted );
		await RunInvaderActions( uninterrupted );
		string expected = ( await Save( uninterrupted ) ).ToJsonString();

		MultiplayerGame resumed = await Resume( cfg, suspendedAt );
		resumed.Step.ShouldBe( SyncStep.Invaders );
		await RunInvaderActions( resumed );

		( await Save( resumed ) ).ToJsonString().ShouldBe( expected );
		resumed.Step.ShouldBe( SyncStep.Slow );
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	[InlineData( 5 )]
	public async Task AGameSavedInTheMiddleOfTheInvaderPhase_CarriesOnWithTheActionsThatAreLeft( int actionsRunBeforeTheSave ) {
		GameConfiguration cfg = TwoSpirits();
		MultiplayerGame original = NewGame( cfg );
		await ReachTheInvaderPhase( original );
		await RunInvaderActions( original, actionsRunBeforeTheSave );
		original.Step.ShouldBe( SyncStep.Invaders );
		await original.AdvanceAsync( original.Spirits[0] ); // finds the next action (this may add a card's action tokens)
		InvaderAction? next = original.NextInvaderAction;
		JsonObject saved = await Save( original );
		await RunInvaderActions( original );
		string expected = ( await Save( original ) ).ToJsonString();

		MultiplayerGame resumed = await Resume( cfg, saved );
		PendingMenu menu = await resumed.AdvanceAsync( resumed.Spirits[0] );
		menu.Kind.ShouldBe( MenuKind.Invaders );
		resumed.NextInvaderAction.ShouldBe( next ); // the same action comes next
		await RunInvaderActions( resumed );

		( await Save( resumed ) ).ToJsonString().ShouldBe( expected );
	}

	[Fact]
	public async Task AGameLoadedInTheMiddleOfACardAndSavedAgainBeforeItsNextStep_StillHasTheBegunCard() {
		GameConfiguration cfg = TwoSpirits();
		MultiplayerGame original = NewGame( cfg );
		await ReachTheInvaderPhase( original );
		Spirit first = original.Spirits[0];
		PendingMenu menu = await original.AdvanceAsync( first );
		while( menu.Kind == MenuKind.Invaders && original.NextInvaderAction!.Gate == "Fear" )
			menu = await ChooseFirst( original, first );
		menu.Kind.ShouldBe( MenuKind.Invaders ); // a land of a card: the card has been begun, its action tokens are on the lands
		JsonObject saved = await Save( original );

		MultiplayerGame resumed = await Resume( cfg, saved );
		JsonObject savedAgain = await Save( resumed ); // (before the next step: if the begun card were forgotten here, a third game would begin it twice)

		savedAgain["Multiplayer"]!["Invader"]!.ToJsonString().ShouldBe( saved["Multiplayer"]!["Invader"]!.ToJsonString() );
		savedAgain.ToJsonString().ShouldBe( saved.ToJsonString() );
	}

	[Fact]
	public async Task AGameWithCoursingPathsInPlay_CanBeSavedAndLoaded() {
		// (Bargain of Coursing Paths marks 2 lands; the token used to be saved but could not be loaded, so a rollback would have failed)
		GameConfiguration cfg = TwoSpirits();
		MultiplayerGame original = NewGame( cfg );
		Type type = typeof( BargainOfCoursingPaths ).GetNestedType( "CoursingPaths", System.Reflection.BindingFlags.NonPublic )!;
		var token = (IToken)Activator.CreateInstance( type, original.Spirits[1] )!;
		await Task.Run( () => {
			ActionScope.Initialize( original.GameState.RootScope );
			original.GameState.Island.Boards[0].Spaces.ScopeTokens().First().Adjust( token, 1 );
		} );
		JsonObject saved = await Save( original );

		MultiplayerGame resumed = await Resume( cfg, saved );

		( await Save( resumed ) ).ToJsonString().ShouldBe( saved.ToJsonString() );
		await Task.Run( () => {
			ActionScope.Initialize( resumed.GameState.RootScope );
			Space marked = resumed.GameState.Island.Boards[0].Spaces.ScopeTokens().First( s => s.OfType<IHandleTokenAdded>().Any( t => t.GetType() == type ) );
			marked.OfType<IHandleTokenAdded>().Single( t => t.GetType() == type ).ShouldNotBeNull();
		} );
	}

	[Fact]
	public async Task ABoardAddedToTheIsland_IsKeptByASaveAndLoad_AndTakenAwayByLoadingAnEarlierSave() {
		// (Dream of the Untouched Land adds a board; a rollback has to take it away again, and a freshly built game has to get it back)
		GameConfiguration cfg = TwoSpirits();
		MultiplayerGame original = NewGame( cfg );
		JsonObject before = await Save( original );
		await Task.Run( () => {
			ActionScope.Initialize( original.GameState.RootScope );
			Island island = original.GameState.Island;
			BoardOrientation orientation = island.AvailableConnections()[0];
			string name = BoardFactory.AvailableBoards.Except( island.Boards.Select( bd => bd.Name ) ).First();
			island.AddBoard( BoardFactory.Build( name, orientation ).Sides[0], island.Boards[0].Sides[0] );
		} );
		original.GameState.Island.Boards.Length.ShouldBe( 3 );
		JsonObject after = await Save( original );

		MultiplayerGame resumed = await Resume( cfg, after );
		resumed.GameState.Island.Boards.Select( bd => bd.Name ).ShouldBe( original.GameState.Island.Boards.Select( bd => bd.Name ) ); // on a game built with 2 boards
		( await Save( resumed ) ).ToJsonString().ShouldBe( after.ToJsonString() );

		await Task.Run( () => { ActionScope.Initialize( original.GameState.RootScope ); original.Load( before ); } ); // a rollback
		original.GameState.Island.Boards.Length.ShouldBe( 2 );
		( await Save( original ) ).ToJsonString().ShouldBe( before.ToJsonString() );
	}

	[Fact]
	public async Task ABargainsLowerEnergyTrack_SurvivesASaveAndLoad() {
		GameConfiguration cfg = OneSpirit();
		MultiplayerGame original = NewGame( cfg );
		Spirit spirit = original.Spirits[0];
		int built = spirit.Presence.Energy.Slots.First( t => t.Energy.HasValue ).Energy!.Value;
		spirit.Presence.AdjustEnergyTrackDueToBargain( -1 ); // as Bargain of Coursing Paths does
		JsonObject saved = await Save( original );

		MultiplayerGame resumed = await Resume( cfg, saved );

		resumed.Spirits[0].Presence.Energy.Slots.First( t => t.Energy.HasValue ).Energy.ShouldBe( built - 1 );
		resumed.Spirits[0].Presence.EnergyPerTurn.ShouldBe( spirit.Presence.EnergyPerTurn );
		( await Save( resumed ) ).ToJsonString().ShouldBe( saved.ToJsonString() );
	}

	[Fact]
	public async Task TheFileRoundTrips_ThroughDisk() {
		GameConfiguration cfg = TwoSpirits();
		MultiplayerGame original = NewGame( cfg );
		await ReachTheInvaderPhase( original );
		JsonObject saved = await Save( original );
		string path = Path.Combine( Path.GetTempPath(), $"multiplayer-game-{Guid.NewGuid():N}.json" );
		try {
			MultiplayerGameFile.Write( path, cfg, saved );

			var (game, config) = await Task.Run( () => MultiplayerGameFile.Read( path, TestGames.GameBuilder ) );

			config.Spirits.ShouldBe( cfg.Spirits );
			( await Save( game ) ).ToJsonString().ShouldBe( saved.ToJsonString() );
		}
		finally {
			File.Delete( path );
		}
	}

	[Fact]
	public async Task ASaveOfAnotherSizeOfGame_IsRefused() {
		MultiplayerGame two = NewGame( TwoSpirits() );
		JsonObject saved = await Save( two );

		await Should.ThrowAsync<InvalidOperationException>( async () => await Resume( OneSpirit(), saved ) );
	}

	#region PromptTimeout and Suspended

	/// <summary> A one-spirit game at its first Growth menu, with the prompt timeout set. </summary>
	static async Task<(MultiplayerGame game, Spirit spirit, PendingMenu menu)> AtTheFirstGrowthMenu() {
		MultiplayerGame game = NewGame( OneSpirit() );
		game.PromptTimeout = TimeSpan.FromMilliseconds( 300 );
		PendingMenu menu = await game.AdvanceAsync( game.Spirits[0] );
		menu.Kind.ShouldBe( MenuKind.Growth );
		return (game, game.Spirits[0], menu);
	}

	static int IndexOfPlacePresence( PendingMenu menu ) => Array.FindIndex( menu.Options, o => o.Title.StartsWith( "Place Presence" ) );

	[Fact]
	public async Task APromptThatIsNotAnswered_UndoesTheCommit_AndReturnsSuspendedWithTheSave() {
		var (game, spirit, menu) = await AtTheFirstGrowthMenu();
		JsonObject before = await Save( game );
		int version = game.Version;
		int place = IndexOfPlacePresence( menu );
		place.ShouldBeGreaterThanOrEqualTo( 0 );

		PendingMenu result = await game.ChooseAsync( spirit, place ); // nobody answers its "Select Presence to place" prompt

		result.Kind.ShouldBe( MenuKind.Suspended );
		result.Checkpoint!.ToJsonString().ShouldBe( before.ToJsonString() );
		game.Version.ShouldBe( version );
		( await Save( game ) ).ToJsonString().ShouldBe( before.ToJsonString() ); // the game is as it was
		PendingMenu again = await game.AdvanceAsync( spirit );
		again.Kind.ShouldBe( MenuKind.Growth );
		again.Options.Select( o => o.Title ).ShouldBe( menu.Options.Select( o => o.Title ) );
	}

	[Fact]
	public async Task AfterASuspend_TheSpiritCanStartTheActionOverAndAnswerIt() {
		var (game, spirit, menu) = await AtTheFirstGrowthMenu();
		int place = IndexOfPlacePresence( menu );
		JsonObject before = await Save( game );
		( await game.ChooseAsync( spirit, place ) ).Kind.ShouldBe( MenuKind.Suspended );
		game.PromptTimeout = null; // now a person is there

		PendingMenu next = await ChooseFirst( game, spirit, place );

		next.Kind.ShouldNotBe( MenuKind.Suspended );
		( await Save( game ) ).ToJsonString().ShouldNotBe( before.ToJsonString() ); // the action ran this time
	}

	[Fact]
	public async Task ASuspendInOneSpiritsAction_LeavesTheOtherSpiritsAsTheyWere() {
		MultiplayerGame game = NewGame( TwoSpirits() );
		await game.AdvanceAsync( game.Spirits[0] );
		await game.AdvanceAsync( game.Spirits[1] ); // both in Growth
		PendingMenu secondsMenu = await game.AdvanceAsync( game.Spirits[1] );
		game.PromptTimeout = TimeSpan.FromMilliseconds( 300 );
		JsonObject before = await Save( game );

		PendingMenu result = await game.ChooseAsync( game.Spirits[0], IndexOfPlacePresence( await game.AdvanceAsync( game.Spirits[0] ) ) );

		result.Kind.ShouldBe( MenuKind.Suspended );
		( await Save( game ) ).ToJsonString().ShouldBe( before.ToJsonString() );
		( await game.AdvanceAsync( game.Spirits[1] ) ).Options.Select( o => o.Title ).ShouldBe( secondsMenu.Options.Select( o => o.Title ) );
	}

	#endregion PromptTimeout and Suspended
}
