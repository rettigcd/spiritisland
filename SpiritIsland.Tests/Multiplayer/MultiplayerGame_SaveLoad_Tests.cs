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

	/// <summary> Seat 0 runs the units of the Invader phase (answering any prompt with its first option) until <paramref name="units"/> have run, or the phase ends. </summary>
	static async Task RunInvaderUnits( MultiplayerGame game, int units = int.MaxValue ) {
		PendingMenu menu = await game.AdvanceAsync( game.Spirits[0] );
		for( int i = 0; i < units && menu.Kind == MenuKind.Invaders; ++i )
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
		await RunInvaderUnits( uninterrupted );
		string expected = ( await Save( uninterrupted ) ).ToJsonString();

		MultiplayerGame resumed = await Resume( cfg, suspendedAt );
		resumed.Step.ShouldBe( SyncStep.Invaders );
		await RunInvaderUnits( resumed );

		( await Save( resumed ) ).ToJsonString().ShouldBe( expected );
		resumed.Step.ShouldBe( SyncStep.Slow );
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	[InlineData( 5 )]
	public async Task AGameSavedInTheMiddleOfTheInvaderPhase_CarriesOnWithTheUnitsThatAreLeft( int unitsRunBeforeTheSave ) {
		GameConfiguration cfg = TwoSpirits();
		MultiplayerGame original = NewGame( cfg );
		await ReachTheInvaderPhase( original );
		await RunInvaderUnits( original, unitsRunBeforeTheSave );
		original.Step.ShouldBe( SyncStep.Invaders );
		await original.AdvanceAsync( original.Spirits[0] ); // finds the next unit (this may add a card's action tokens)
		InvaderUnit? next = original.NextInvaderUnit;
		JsonObject saved = await Save( original );
		await RunInvaderUnits( original );
		string expected = ( await Save( original ) ).ToJsonString();

		MultiplayerGame resumed = await Resume( cfg, saved );
		PendingMenu menu = await resumed.AdvanceAsync( resumed.Spirits[0] );
		menu.Kind.ShouldBe( MenuKind.Invaders );
		resumed.NextInvaderUnit.ShouldBe( next ); // the same unit comes next
		await RunInvaderUnits( resumed );

		( await Save( resumed ) ).ToJsonString().ShouldBe( expected );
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
