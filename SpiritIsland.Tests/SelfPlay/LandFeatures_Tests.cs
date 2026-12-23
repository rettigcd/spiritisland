#nullable enable
using SpiritIsland.Agent;
using SpiritIsland.SelfPlay;

namespace SpiritIsland.Tests.SelfPlay;

/// <summary> The per-land and whole-game features (docs/self-play/features.md, sections 1 and 2). </summary>
public class LandFeatures_Tests {

	static GameState NewGame() {
		var game = new AgentGame( new NewGameRequest( RiverSurges.Name, "A", 1, null, 0 ) );
		ActionScope.Initialize( game.GameState.RootScope );
		return game.GameState;
	}

	/// <summary> The land with this label, emptied of tokens, and with the three invader slots emptied. </summary>
	static Space Blank( GameState gs, string label ) {
		foreach( InvaderSlot slot in gs.InvaderDeck.ActiveSlots ) slot.Cards.Clear();
		Space s = gs.Spaces_Existing.Single( x => x.SpaceSpec.Label == label );
		return s.Given_ClearTokens();
	}

	static double Get( GameState gs, string label, string name ) {
		var land = LandFeatures.Lands( gs ).Single( l => l.Label == label );
		return land.Values[Array.IndexOf( LandFeatures.LandNames, name )];
	}

	[Fact]
	public void Lands_OneVectorPerLandInPlay_NoOceans_EachTheLengthOfTheNames() {
		GameState gs = NewGame();

		var lands = LandFeatures.Lands( gs );

		lands.Count.ShouldBe( gs.Spaces_Existing.Count( s => !s.SpaceSpec.IsOcean ) );
		lands.ShouldAllBe( l => l.Values.Length == LandFeatures.LandNames.Length );
		LandFeatures.Game( gs ).Length.ShouldBe( LandFeatures.GameNames.Length );
	}

	[Fact]
	public void Coastal_AndStoppable_AreOpposites_AndFollowTheLand() {
		GameState gs = NewGame();

		foreach( Space s in gs.Spaces_Existing.Where( s => !s.SpaceSpec.IsOcean ) ) {
			string label = s.SpaceSpec.Label;
			Get( gs, label, "coastal" ).ShouldBe( s.SpaceSpec.IsCoastal ? 1 : 0 );
			Get( gs, label, "stoppable" ).ShouldBe( s.SpaceSpec.IsCoastal ? 0 : 1 );
		}
	}

	[Fact]
	public void Ravage_NeedsTheCardToMatch_AndAnInvaderToBeThere() {
		GameState gs = NewGame();
		Space s = Blank( gs, "A5" );
		s.Given_HasTokens( "2D@2" );
		gs.InvaderDeck.Ravage.Cards.Add( s.BuildInvaderCard() );
		Get( gs, "A5", "ravage" ).ShouldBe( 0 ); // matches, but no Invaders

		s.Given_HasTokens( "1E@1" );

		Get( gs, "A5", "ravage" ).ShouldBe( 1 );
	}

	[Fact]
	public void Damage_IsAttackOfEveryInvader_AndGapIsWhatDefendDoesNotCover() {
		GameState gs = NewGame();
		Space s = Blank( gs, "A5" );
		s.Given_HasTokens( "1C@3,1T@2,1E@1" ); // 3 + 2 + 1
		s.Init( Token.Defend, 4 );

		Get( gs, "A5", "dmg" ).ShouldBe( 6 );
		Get( gs, "A5", "defend" ).ShouldBe( 4 );
		Get( gs, "A5", "gap" ).ShouldBe( 2 );
	}

	[Fact]
	public void BlightAdds_OnlyWhenTheRavageGapIsTwo_AndCascades_OnABlightedLand() {
		GameState gs = NewGame();
		Space s = Blank( gs, "A5" );
		s.Given_HasTokens( "1T@2" );
		gs.InvaderDeck.Ravage.Cards.Add( s.BuildInvaderCard() );

		Get( gs, "A5", "blightAdds" ).ShouldBe( 1 );
		Get( gs, "A5", "cascade" ).ShouldBe( 0 );

		s.Init( Token.Blight, 1 );
		Get( gs, "A5", "cascade" ).ShouldBe( 1 );

		s.Init( Token.Defend, 1 );
		Get( gs, "A5", "blightAdds" ).ShouldBe( 0 ); // gap 1: no blight
		Get( gs, "A5", "cascade" ).ShouldBe( 0 );
	}

	[Fact]
	public void DahanLeft_LosesOneDahanPerTwoDamage_WhenARavageIsDue() {
		GameState gs = NewGame();
		Space s = Blank( gs, "A5" );
		s.Given_HasTokens( "1C@3,1E@1,3D@2" ); // gap 4: two Dahan lost
		gs.InvaderDeck.Ravage.Cards.Add( s.BuildInvaderCard() );

		Get( gs, "A5", "dahanLeft" ).ShouldBe( 1 );
	}

	[Fact]
	public void Dist_IsZeroOnPresence_AndGrowsWithSteps() {
		GameState gs = NewGame();
		Spirit spirit = gs.Spirits.Single();
		Space on = spirit.Presence.Lands.First();

		Get( gs, on.SpaceSpec.Label, "dist" ).ShouldBe( 0 );
		Get( gs, on.SpaceSpec.Label, "presence" ).ShouldBeGreaterThan( 0 );
		foreach( Space a in on.Adjacent.Where( a => !a.SpaceSpec.IsOcean && spirit.Presence.CountOn( a ) == 0 ) )
			Get( gs, a.SpaceSpec.Label, "dist" ).ShouldBe( 1 );
	}

	[Fact]
	public void Game_BlightLeftAndFlipped_FollowTheCard() {
		GameState gs = NewGame();

		double[] g = LandFeatures.Game( gs );

		g[Array.IndexOf( LandFeatures.GameNames, "pool" )].ShouldBe( gs.BlightCard.BlightCount );
		g[Array.IndexOf( LandFeatures.GameNames, "flipped" )].ShouldBe( 0 );
		g[Array.IndexOf( LandFeatures.GameNames, "spirits" )].ShouldBe( 1 );
	}
}
