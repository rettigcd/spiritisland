using System.Reflection;

namespace SpiritIsland.Tests.Serialization;

/// <summary>
/// A game that is saved and loaded onto a freshly built one must play on as the original would have. Each test arranges something in a game,
/// restores its JSON onto a second game built the same way, and checks what the original had.
/// </summary>
public class SaveLoadFixes_Tests {

	static readonly GameBuilder _builder = new(
		new Basegame.GameComponentProvider(),
		new BranchAndClaw.GameComponentProvider(),
		new FeatherAndFlame.GameComponentProvider(),
		new JaggedEarth.GameComponentProvider(),
		new NatureIncarnate.GameComponentProvider(),
		new Horizons.GameComponentProvider() );

	static GameConfiguration OneSpirit( string spirit ) => new GameConfiguration { ShuffleNumber = 3 }.ConfigSpirits( spirit ).ConfigBoards( "A" );

	/// <summary> Builds the game, lets <paramref name="arrange"/> change it, saves it and loads the save onto a second game. The second game is the current one afterwards. </summary>
	static (GameState original, GameState restored, JsonObject json) Restore( GameConfiguration cfg, Action<GameState>? arrange = null, Action<JsonObject>? editJson = null ) {
		GameState original = _builder.BuildGame( cfg );
		ActionScope.Initialize( original.RootScope );
		arrange?.Invoke( original );
		JsonObject json = original.ToJson( new GameStateSerializationContext( original ) );
		editJson?.Invoke( json );

		GameState restored = _builder.BuildGame( cfg );
		ActionScope.Initialize( restored.RootScope );
		restored.RestoreFromJson( json, new GameStateSerializationContext( restored ) );
		return (original, restored, json);
	}

	static Type Nested( Type outer, string name ) => outer.GetNestedType( name, BindingFlags.NonPublic | BindingFlags.Public )!;

	[Fact]
	public void ThePerTurnEnergyAndCardPlays_AreSavedNotWorkedOutAgain() {
		// (they are kept up to date as slots are revealed, and can differ from what the revealed slots give)
		var (_, restored, _) = Restore( OneSpirit( RiverSurges.Name ), editJson: json => {
			var presence = (JsonArray)json["Spirits"]![0]!["Presence"]!;
			presence[5] = 9;
			presence[6] = 7;
		} );

		restored.Spirits[0].Presence.EnergyPerTurn.ShouldBe( 9 );
		restored.Spirits[0].Presence.CardPlayPerTurn.ShouldBe( 7 );
	}

	[Fact]
	public void ABargainsLowerEnergyTrack_SurvivesASaveAndLoad() {
		int built = 0;
		var (original, restored, _) = Restore( OneSpirit( VitalStrength.Name ), gs => {
			SpiritPresence presence = gs.Spirits[0].Presence;
			built = presence.Energy.Slots.First( t => t.Energy.HasValue ).Energy!.Value;
			presence.AdjustEnergyTrackDueToBargain( -1 ); // as Bargain of Coursing Paths does
		} );

		restored.Spirits[0].Presence.Energy.Slots.First( t => t.Energy.HasValue ).Energy.ShouldBe( built - 1 );
		restored.Spirits[0].Presence.EnergyPerTurn.ShouldBe( original.Spirits[0].Presence.EnergyPerTurn );
	}

	[Fact]
	public async Task BackAgainstTheWall_StillGivesEachSpiritAnExtraEnergyAndCardPlayWhenItCollectsEnergy_AfterALoad() {
		var (original, restored, _) = Restore( OneSpirit( RiverSurges.Name ), gs => {
			var card = new BranchAndClaw.BackAgainstTheWall { CardFlipped = true };
			gs.BlightCard = card;
			card.Immediately.ActAsync( gs ).GetAwaiter().GetResult();
		} );
		Spirit loaded = restored.Spirits[0];
		loaded.Energy = 0;
		loaded.TempCardPlayBoost = 0;
		await loaded.EndGrowth();
		int loadedEnergy = loaded.Energy;
		int loadedBoost = loaded.TempCardPlayBoost;

		ActionScope.Initialize( original.RootScope );
		Spirit unbroken = original.Spirits[0];
		unbroken.Energy = 0;
		unbroken.TempCardPlayBoost = 0;
		await unbroken.EndGrowth();

		loadedEnergy.ShouldBe( unbroken.Energy );
		loadedBoost.ShouldBe( unbroken.TempCardPlayBoost );
		loadedBoost.ShouldBe( 1 );
	}

	[Fact]
	public async Task AidFromLesserSpirits_StillGivesTheFreeCardEveryTurn_AfterALoad() {
		Type mod = Nested( typeof( BranchAndClaw.AidFromLesserSpirits ), "FreeCardEachTurn" );
		PowerCard card = null!;
		var (_, restored, _) = Restore( OneSpirit( RiverSurges.Name ), gs => {
			card = gs.Spirits[0].Hand.First();
			gs.Spirits[0].Hand.Remove( card ); // (the free card is not in the hand)
			gs.Spirits[0].Mods.Add( (ISpiritMod)Activator.CreateInstance( mod, card )! );
		} );
		Spirit loaded = restored.Spirits[0];
		loaded.Mods.OfType<IRunAfterEnergyCollected>().Count().ShouldBe( 1 );

		await loaded.EndGrowth();

		loaded.GetActionMenu( card.Speed ).Select( a => a.Title ).ShouldContain( card.Title );
	}

	[Fact]
	public void ManyMindsBeast_LoadsAsTheSpiritsOwnToken_NotASecondOne() {
		var (_, restored, _) = Restore( OneSpirit( JaggedEarth.ManyMindsMoveAsOne.Name ), gs => {
			var beast = ( (JaggedEarth.AJoiningOfSwarmsAndFlocks)gs.Spirits[0].Presence.Token ).BeastToken;
			gs.Island.Boards[0].Spaces.ScopeTokens().First( s => !s.SpaceSpec.IsOcean ).Init( beast, 1 );
		} );

		var own = ( (JaggedEarth.AJoiningOfSwarmsAndFlocks)restored.Spirits[0].Presence.Token ).BeastToken;
		Space land = restored.Island.Boards[0].Spaces.ScopeTokens().First( s => s[own] == 1 );
		land.OfType<JaggedEarth.ManyMindsBeast>().Count().ShouldBe( 1 );
	}

	[Fact]
	public async Task SunsGainEnergyAnAdditionalTime_IsNotLostBySaveBetweenTheActionAndTheEndOfGrowth() {
		var (original, restored, _) = Restore( OneSpirit( RiverSurges.Name ), gs =>
			new GainEnergyAnAdditionalTime().ActAsync( gs.Spirits[0] ).GetAwaiter().GetResult() );
		Spirit loaded = restored.Spirits[0];
		int perTurn = loaded.EnergyPerTurn;
		loaded.Energy = 0;

		await loaded.EndGrowth();
		loaded.Energy.ShouldBe( 2 * perTurn ); // the energy, and once more
		await loaded.EndGrowth();
		loaded.Energy.ShouldBe( 3 * perTurn ); // only once more: it is gone

		original.Spirits[0].Mods.OfType<IRunAfterEnergyCollected>().Count().ShouldBe( 1 ); // (the original had it too)
	}

	[Fact]
	public void LoadingASaveOntoTheSameGame_TakesAwayAModAddedSince_AndDoesNotDoubleOneThatWasSaved() {
		// (a rewind or a rolled-back action: the mod an action added after the save must not stay, or the replay adds it again)
		GameState game = _builder.BuildGame( OneSpirit( RiverSurges.Name ) );
		ActionScope.Initialize( game.RootScope );
		Spirit spirit = game.Spirits[0];
		spirit.Mods.OfType<IRunAfterEnergyCollected>().ShouldBeEmpty();
		JsonObject before = game.ToJson( new GameStateSerializationContext( game ) );
		new GainEnergyAnAdditionalTime().ActAsync( spirit ).GetAwaiter().GetResult(); // adds a mod
		JsonObject during = game.ToJson( new GameStateSerializationContext( game ) );

		game.RestoreFromJson( before, new GameStateSerializationContext( game ) );
		spirit.Mods.OfType<IRunAfterEnergyCollected>().ShouldBeEmpty(); // the one added after the save is gone

		game.RestoreFromJson( during, new GameStateSerializationContext( game ) );
		spirit.Mods.OfType<IRunAfterEnergyCollected>().Count().ShouldBe( 1 );
		game.RestoreFromJson( during, new GameStateSerializationContext( game ) );
		spirit.Mods.OfType<IRunAfterEnergyCollected>().Count().ShouldBe( 1 ); // and loading it again does not add a second
	}

	[Fact]
	public void VolcanosExtraRange_SurvivesASaveAndLoad() {
		var (_, restored, _) = Restore( OneSpirit( JaggedEarth.VolcanoLoomingHigh.Name ) );

		restored.Spirits[0].PowerRangeCalc.ShouldBeOfType<JaggedEarth.VolcanicPeaksTowerOverTheLandscape>();
	}

	[Fact]
	public void DefendPerPresence_KeepsFollowingPresence_AfterASaveAndLoad() {
		// Boon of Swarming Bedevilment: each presence grants Defend 1 in its land, kept up to date as presence comes and goes.
		Space Land( GameState gs ) => gs.Island.Boards[0][1].ScopeSpace; // (no presence there to start)
		var (_, restored, _) = Restore( OneSpirit( RiverSurges.Name ), gs => {
			gs.AddIslandMod( new PresenceCountDefend( gs.Spirits[0].Presence, "🐝" ) );
			Land( gs ).AddAsync( gs.Spirits[0].Presence.Token, 2 ).GetAwaiter().GetResult();
		} );
		Land( restored ).Defend.Count.ShouldBe( 2 );

		Land( restored ).RemoveAsync( restored.Spirits[0].Presence.Token, 1 ).GetAwaiter().GetResult();

		// (a load used to leave the saved Defend 2 on the board beside a new token: Defend 3)
		Land( restored ).Defend.Count.ShouldBe( 1 );
	}

	[Fact]
	public void ToweringRootsExtraRangeFromIncarna_SurvivesASaveAndLoad() {
		var (_, restored, _) = Restore( OneSpirit( NatureIncarnate.ToweringRootsOfTheJungle.Name ) );

		restored.Spirits[0].PowerRangeCalc.ShouldBeOfType<NatureIncarnate.HeartTree>();
	}

	[Fact]
	public void BreathOfDarknessTargetingTheEndlessDark_SurvivesASaveAndLoad() {
		var (_, restored, _) = Restore( OneSpirit( NatureIncarnate.BreathOfDarknessDownYourSpine.Name ) );

		restored.Spirits[0].PowerRangeCalc.ShouldBeOfType<NatureIncarnate.ShadowTouchedRealm_RangeCalculator>();
	}

	[Fact]
	public void EncirclesPackHunting_SurvivesASaveAndLoad_AndCanTarget() {
		var (_, restored, _) = Restore( OneSpirit( BranchAndClaw.SharpFangs.Name ).ConfigAspects( [BranchAndClaw.Encircle.ConfigKey] ) );

		Spirit spirit = restored.Spirits[0];
		spirit.PowerRangeCalc.ShouldBeOfType<BranchAndClaw.PackHunting>();
		// (it used to read a Previous calculator it never had)
		Space land = spirit.Presence.Lands.First();
		spirit.PowerRangeCalc.GetTargetingRoute( land, new TargetCriteria( 0 ) ).Targets.ShouldContain( land );
	}

	[Fact]
	public void ABargainOfCoursingPathsMark_CanBeSavedAndLoaded() {
		Type mark = Nested( typeof( BargainOfCoursingPaths ), "CoursingPaths" );
		var (_, restored, _) = Restore( OneSpirit( RiverSurges.Name ), gs =>
			gs.Island.Boards[0].Spaces.ScopeTokens().First().Adjust( (IToken)Activator.CreateInstance( mark, gs.Spirits[0] )!, 1 ) );

		restored.Island.Boards[0].Spaces.ScopeTokens().Any( s => s.OfType<IHandleTokenAdded>().Any( t => t.GetType() == mark ) ).ShouldBeTrue();
	}

	[Fact]
	public void ABoardAddedToTheIsland_IsKeptByASaveAndLoad() {
		// (Dream of the Untouched Land adds one: a game built with 1 board has to get it back)
		var (original, restored, _) = Restore( OneSpirit( RiverSurges.Name ), gs => {
			Island island = gs.Island;
			BoardOrientation orientation = island.AvailableConnections()[0];
			string name = BoardFactory.AvailableBoards.Except( island.Boards.Select( b => b.Name ) ).First();
			island.AddBoard( BoardFactory.Build( name, orientation ).Sides[0], island.Boards[0].Sides[0] );
		} );

		restored.Island.Boards.Select( b => b.Name ).ShouldBe( original.Island.Boards.Select( b => b.Name ) );
		restored.Island.Boards.Length.ShouldBe( 2 );
		Touches( restored.Island.Boards[0], restored.Island.Boards[1] ).ShouldBeTrue(); // the added board is joined to the first one
	}

	[Fact]
	public void ABoardAddedWhereverItFits_HasTheSameNeighboursAfterASaveAndLoad() {
		// Found by the self-play runner: Dream of the Untouched Land put the new board at a random place but joined side 0 to
		// side 0, and a load joins the sides that touch there, so the lands next to each other changed with a restore.
		int count = OneSpiritIsland().AvailableConnections().Length;
		count.ShouldBeGreaterThan( 1 );
		for( int i = 0; i < count; ++i ) {
			var (original, restored, _) = Restore( OneSpirit( RiverSurges.Name ), gs => {
				Island island = gs.Island;
				BoardOrientation orientation = island.AvailableConnections()[i];
				string name = BoardFactory.AvailableBoards.Except( island.Boards.Select( b => b.Name ) ).First();
				island.AddBoard( BoardFactory.Build( name, orientation ) );
			} );
			Neighbours( restored ).ShouldBe( Neighbours( original ), $"placement {i}" );
			Neighbours( original ).ShouldNotBeEmpty( $"placement {i}" );
		}
	}

	Island OneSpiritIsland() => _builder.BuildGame( OneSpirit( RiverSurges.Name ) ).Island;

	/// <summary> The pairs of lands on different boards that are next to each other. </summary>
	static string[] Neighbours( GameState gs ) => [.. gs.Island.Boards[0].Spaces_Unfiltered
		.SelectMany( s => s.Adjacent_Existing.Where( n => gs.Island.Boards[1].Spaces_Unfiltered.Contains( n ) ).Select( n => s.Label + "-" + n.Label ) )
		.Order()];

	static bool Touches( Board a, Board b ) =>a.Spaces_Unfiltered.Any( s => s.Adjacent_Existing.Any( n => b.Spaces_Unfiltered.Contains( n ) ) );

	[Fact]
	public void LoadingAnEarlierSave_TakesAwayABoardThatWasAddedSince() {
		GameConfiguration cfg = OneSpirit( RiverSurges.Name );
		GameState game = _builder.BuildGame( cfg );
		ActionScope.Initialize( game.RootScope );
		JsonObject before = game.ToJson( new GameStateSerializationContext( game ) );
		Island island = game.Island;
		BoardOrientation orientation = island.AvailableConnections()[0];
		string name = BoardFactory.AvailableBoards.Except( island.Boards.Select( b => b.Name ) ).First();
		island.AddBoard( BoardFactory.Build( name, orientation ).Sides[0], island.Boards[0].Sides[0] );
		game.Island.Boards.Length.ShouldBe( 2 );

		Board first = game.Island.Boards[0];
		Board added = game.Island.Boards[1];
		Touches( first, added ).ShouldBeTrue();

		game.RestoreFromJson( before, new GameStateSerializationContext( game ) ); // a rewind

		game.Island.Boards.Length.ShouldBe( 1 );
		game.Island.Boards[0].ShouldBeSameAs( first ); // the board that stays is not built again
		Touches( first, added ).ShouldBeFalse(); // and its lands are no longer next to the board that is gone
	}


	[Fact]
	public void AnEntityOnSeveralSpaces_ComesBackAsOneInstance() {
		// Ocean's Drowning is put on the ocean of every board: with two boards, a save loaded and saved again must still hold it once.
		GameConfiguration cfg = new GameConfiguration { ShuffleNumber = 3 }.ConfigSpirits( Ocean.Name, RiverSurges.Name ).ConfigBoards( "A", "B" );
		var (original, restored, json) = Restore( cfg );

		JsonObject again = restored.ToJson( new GameStateSerializationContext( restored ) );

		string[] keys = [.. ( (JsonObject)again["Tokens"]!["EntityLookup"]! ).Select( p => p.Key ).Where( k => k.StartsWith( "Drowning" ) )];
		keys.ShouldBe( ["Drowning"] );
		again["Tokens"]!.ToJsonString().ShouldBe( json["Tokens"]!.ToJsonString() );
	}

	[Fact]
	public void TheGrowthActionsOfEmberEyedBehemothsFourthOption_SurviveASaveAndLoad() {
		// (the fourth option is removed from the track at the end of Growth, but its actions are still in the spirit's used actions)
		var (_, restored, _) = Restore( OneSpirit( EmberEyedBehemoth.Name ), gs => {
			Spirit spirit = gs.Spirits[0];
			spirit.AddActionFactory( new ReclaimAllWithFire().ToGrowth() );
			spirit.AddActionFactory( new EmpowerIncarna().ToGrowth() );
			spirit.AddActionFactory( new MoveOnlyIncarna( 1 ).ToGrowth() );
		} );

		string[] titles = [.. restored.Spirits[0].GetAvailableActions( Phase.Init ).Select( a => a.Title )];
		titles.ShouldContain( "Reclaim All with Fire" );
		titles.ShouldContain( "Empower Incarna" );
		titles.ShouldContain( "Move Incarna - Range 1" );
	}

}
