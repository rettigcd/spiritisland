using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Spirits.ToweringRoots;

public class ToweringRoots_Incarna_Tests : ToweringRoots_Base {

	public ToweringRoots_Incarna_Tests():base() {}

	[Fact]
	public async Task IncarnaProtectsDahanDuringRavage() {
		var tokens = _board[8].ScopeSpace;
		// Given Dahan and town
		await tokens.Dahan.AddDefault(1);
		tokens.InitDefault(Human.Town,1);
		// Given Incarna, Vitality
		Given_IncarnaOn( tokens.SpaceSpec );
		tokens.Init(Token.Vitality,1);

		// When ravage
		await tokens.Ravage();

		// Then: resulting tokens
		tokens.Summary.ShouldBe("1D@2,1T@2,1TRotJ-");

	}

	[Fact]
	public async Task DestroyingPresence_IncludesIncarnaToken_DoesntIncreaseDestroyedCount() {

		// Given: Presence on A2
		_board[2].ScopeSpace.Init( _spirit.Presence.Token, 1 );
		//   And: Incarna on A3
		Given_IncarnaOn( _board[3] );

		// When: destroying presence (via Growth thru Sacrifice)
		await _spirit.When_ResolvingCard<GrowthThroughSacrifice>( u => {
			u.NextDecision.HasPrompt( "Select Presence to destroy" )
				.HasOptions( "TRotJ on A2,TRotJ- on A3" )
				.Choose( "TRotJ- on A3" );

			// Clean up
			u.NextDecision.HasPrompt( "Select location to Remove Blight OR Add Presence" )
				.HasOptions( "A2" )
				.Choose( "A2" );

			u.NextDecision.HasPrompt( "Select Power Option" )
				.HasOptions( "Remove 1 blight from one of your lands,Add 1 presence to one of your lands" )
				.Choose( "Remove 1 blight from one of your lands" );

		} );

		// Then: Incarna is gone
		_gs.Tokens.ToString().ShouldBe( "Island-Mods:[none] BlightCard:[none] A2:1TRotJ A3:[none]" );

		//  And: Destroyed Count is still 0
		_spirit.Presence.Destroyed.Count.ShouldBe( 0 );
	}


	[Fact]
	public async Task MovePresence_IncludesIncarnaToken() {
		// Given: Presence on A2
		_board[2].ScopeSpace.Init( _spirit.Presence.Token, 1 );
		//   And: Incarna on A3
		Given_IncarnaOn( _board[3] );

		// When: moving/pushing presence
		await _spirit.When_ResolvingCard<FlowLikeWaterReachLikeAir>( u => {
			u.NextDecision.HasPrompt( "Select Presence to push." )
				.HasOptions("TRotJ on A2 => A1,TRotJ on A2 => A3,TRotJ on A2 => A4,TRotJ- on A3 => A2,TRotJ- on A3 => A4,Done")
				.Choose("TRotJ- on A3 => A2");
		} );

	}

	[Fact]
	public async Task IncarnaCountAsPresenceForSacredSite() {

		// Given: Presence & Incarna on A2
		_board[2].ScopeSpace.Init( _spirit.Presence.Token, 1 );
		Given_IncarnaOn( _board[2] );

		// When: targetting from Sacred Site
		await _spirit.When_ResolvingCard<BloomingOfTheRocksAndTrees>( u => {

			// Then: Can select things range 1 from SS (
			u.NextDecision.HasPrompt( "Blooming of the Rocks and Trees: Target Space" )
				.HasOptions( "A1,A2,A3,A4,A5,A6" )
				.Choose( "A1" );

			// Cleanup
			u.NextDecision.HasPrompt( "Select action" )
				.HasOptions( "Add 1 Vitality.,Add 1 Wilds." )
				.Choose( "Add 1 Vitality." );
		} );
	}

	[Fact]
	public async Task PresencesSpacesIncludeIncarna() {
		// Given: Incarna on A2
		Given_IncarnaOn( _board[2] );

		// When: target from presence - range 0 (+1 for ToweringRoots Incarna)
		await _spirit.When_ResolvingCard<SapTheStrengthOfMultitudes>( u => {

			// Then: Can select incarna space + adjacents because Towering Roots +1 range for range 0
			u.NextDecision.HasPrompt( "Sap the Strength of Multitudes: Target Space" )
				.HasOptions( "A1,A2,A3,A4" )
				.Choose( "A2" );
		} );
	}

	[Fact]
	public void IsOn_DetectsIncarna() {
		var space = _board[2];

		// First not on island
		_presence.IsOn( space.ScopeSpace ).ShouldBeFalse();
		_presence.IsOn( _board ).ShouldBeFalse();
		_presence.IsOnIsland.ShouldBeFalse();

		// Then add to island
		Given_IncarnaOn( space );

		_presence.IsOn( space.ScopeSpace ).ShouldBeTrue();
		_presence.IsOn( _board ).ShouldBeTrue();
		_presence.IsOnIsland.ShouldBeTrue();

	}

	[Fact]
	public void TokensDeployedOn_IncludesIncarna() {
		// Given: Presence & Incarna on A2
		SpaceSpec space = _board[2];
		space.ScopeSpace.Init( _spirit.Presence.Token, 1 );
		Given_IncarnaOn( space );

		// When: query for what is there
		var tokens = _presence.TokensDeployedOn( space.ScopeSpace )
			.Select( x => x.Text )
			.OrderBy( x => x )
			.Join( "," );

		tokens.ShouldBe( "TRotJ,TRotJ-" );
	}

	[Fact]
	public async Task MoveIncarna_AsPartOfPlacingPresence() {
		_gs.MinorCards = new PowerCardDeck(
			[ // (four different cards: a card is one shared object, and a deck never holds the same card twice)
				PowerCard.ForDecorated(WeepForWhatIsLost.ActAsync),
				PowerCard.For(typeof(Basegame.UncannyMelting)),
				PowerCard.For(typeof(Basegame.VeilTheNightsHunt)),
				PowerCard.For(typeof(Basegame.VisionsOfFieryDoom))
			],
			2,
			PowerType.Minor,
			_gs.Spirits.Length // a pile for each spirit
		);

		Given_IncarnaOn( _board[2] );

		// When: placing presence
		await _spirit.When_Growing( 1, (user) => {
			// --- Draw Card ---
			user.Growth_DrawsPowerCard();
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
			// --- Place Presence ---
			user.NextDecision.HasPrompt( "Select Growth to resolve" )
				.HasOptions( "Place Presence(1),Add Vitality to Incarna" )
				.Choose( "Place Presence(1)" );
			user.NextDecision.HasPrompt( "Select Presence to place" )
				.HasFromOptions("2 energy,2 cardplay,TRotJ- on A2").ChooseFrom("TRotJ- on A2")
				.HasToOptions( "A1,A2,A3,A4" ).ChooseTo( "A4" );
			user.NextDecision.HasPrompt( "Select Growth to resolve" )
				.HasOptions( "Add Vitality to Incarna" )
				.Choose( "Add Vitality to Incarna" );
		} ).ShouldComplete();

		_board[4].ScopeSpace.Summary.ShouldBe( "1TRotJ-,1V" );
		_gs.Tokens.ToVerboseString();

	}

	[Fact]
	public async Task RestoreFromJson_AfterIncarnaMoved_ResyncsIncarnasSpaceCache() {
		// Reproduces the "Incarna is in 2 places at the same time!" bug seen on Towering Roots' 3rd
		// growth (ReplacePresenceWithIncarna): Incarna caches its own space via ITrackMySpaces, kept in
		// sync only through Space.Adjust. A Rewind restores the board by writing straight into the
		// token-count dictionaries (Tokens_ForIsland.FromJson), bypassing Adjust - so before the fix,
		// Incarna's cache kept pointing at wherever it was *before* the restore instead of where the
		// JSON actually puts it. A later move then read the stale cached space, leaving 2 entries in
		// Incarna's cache and throwing.
		Given_IncarnaOn( _board[2] ); // A2

		var serCtx = new GameStateSerializationContext( _gs );
		JsonObject snapshotAtA2 = _gs.Tokens.ToJson( serCtx );

		// Move Incarna the normal way (Adjust keeps the cache correctly in sync at A5).
		await _board[2].ScopeSpace.RemoveAsync( _presence.Incarna, 1 );
		await _board[5].ScopeSpace.AddAsync( _presence.Incarna, 1 );
		_presence.Incarna.Space.SpaceSpec.ShouldBe( (SpaceSpec)_board[5] );

		// Rewind: restore the earlier snapshot (Incarna back on A2) onto the SAME live instance, via a
		// fresh serialization context - exactly what SoloGame.RewindOneAction does.
		Tokens_ForIsland.FromJson( _gs.Tokens, snapshotAtA2, new GameStateSerializationContext( _gs ) );

		// The board itself is correctly restored...
		_board[2].ScopeSpace[_presence.Incarna].ShouldBe( 1 );
		_board[5].ScopeSpace[_presence.Incarna].ShouldBe( 0 );

		// ...and Incarna's own cached Space must agree, not still point at the pre-rewind A5.
		_presence.Incarna.Space.SpaceSpec.ShouldBe( (SpaceSpec)_board[2] );
		_presence.Incarna.IsPlaced.ShouldBeTrue();

		// A subsequent move must not throw "Incarna is in 2 places at the same time!"
		await _presence.Incarna.MoveTo( _board[3].ScopeSpace, allowAdd: false );
		_board[2].ScopeSpace[_presence.Incarna].ShouldBe( 0 );
		_board[3].ScopeSpace[_presence.Incarna].ShouldBe( 1 );
	}

	[Fact]
	public void SpaceDoestRepeat() {
		// Given: Presence & Incarna on A2
		_board[2].ScopeSpace.Init( _spirit.Presence.Token, 1 );
		Given_IncarnaOn( _board[2] );

		_presence.Lands.Count().ShouldBe( 1 );
	}


}
