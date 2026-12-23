#nullable enable
using SpiritIsland.Agent;
using SpiritIsland.SelfPlay;

namespace SpiritIsland.Tests.SelfPlay;

/// <summary> What the spirit's actions did to the board, read off consecutive observations (docs/self-play/features.md, 3.1). </summary>
public class EffectTally_Tests {

	static GameState NewGame() {
		var game = new AgentGame( new NewGameRequest( RiverSurges.Name, "A", 1, null, 0 ) );
		ActionScope.Initialize( game.GameState.RootScope );
		return game.GameState;
	}

	static Space Land( GameState gs, string label ) => gs.Spaces_Existing.Single( x => x.SpaceSpec.Label == label );

	/// <summary> A5 and A7 emptied; A5 has a Ravage due and the invaders given. </summary>
	static (GameState, Space, Space) Setup( string a5Tokens ) {
		GameState gs = NewGame();
		foreach( InvaderSlot slot in gs.InvaderDeck.ActiveSlots ) slot.Cards.Clear();
		Space a5 = Land( gs, "A5" ).Given_ClearTokens(), a7 = Land( gs, "A7" ).Given_ClearTokens();
		a5.Given_HasTokens( a5Tokens );
		gs.InvaderDeck.Ravage.Cards.Add( a5.BuildInvaderCard() );
		return (gs, a5, a7);
	}

	static double Of( EffectTally t, string name ) => t.Sum[Array.IndexOf( EffectTally.Names, name )];

	[Fact]
	public void AnInvaderThatLeaves_AndIsFoundElsewhere_IsMoved_NotDestroyed() {
		var (gs, a5, a7) = Setup( "1T@2" );
		var sut = new EffectTally();
		sut.Observe( gs );

		a5.Given_ClearTokens(); a7.Given_HasTokens( "1T@2" ); // pushed
		sut.Observe( gs );

		Of( sut, "townMoved" ).ShouldBe( 1 );
		Of( sut, "townDestroyed" ).ShouldBe( 0 );
		Of( sut, "strLeftRavage" ).ShouldBe( 2 ); // attack 2, from a land with a Ravage due
	}

	[Fact]
	public void AnInvaderThatLeaves_AndIsNotFoundElsewhere_IsDestroyed_AndCutsTheRavageGap() {
		var (gs, a5, _) = Setup( "1C@3,1E@1" ); // damage 4
		var sut = new EffectTally();
		sut.Observe( gs );

		a5.Given_InitSummary( "1E@1" ); // the City is gone: damage 1
		sut.Observe( gs );

		Of( sut, "cityDestroyed" ).ShouldBe( 1 );
		Of( sut, "cityMoved" ).ShouldBe( 0 );
		Of( sut, "gapCut" ).ShouldBe( 3 );
	}

	[Fact]
	public void Defend_OnALandWithARavageDue_IsCounted_AndCutsTheGap() {
		var (gs, a5, _) = Setup( "1T@2" );
		var sut = new EffectTally();
		sut.Observe( gs );

		a5.Init( Token.Defend, 2 );
		sut.Observe( gs );

		Of( sut, "defendAdded" ).ShouldBe( 2 );
		Of( sut, "defendOnRavage" ).ShouldBe( 2 );
		Of( sut, "gapCut" ).ShouldBe( 2 );
		Of( sut, "blightAddsCut" ).ShouldBe( 1 ); // gap was 2 (would blight), now 0
	}

	[Fact]
	public void EnergyGained_IsCounted() {
		var (gs, _, _) = Setup( "1T@2" );
		var sut = new EffectTally();
		sut.Observe( gs );

		gs.Spirits.Single().Energy += 3;
		sut.Observe( gs );

		Of( sut, "energy" ).ShouldBe( 3 );
	}

	[Fact]
	public void TwoObservationsOfTheSameBoard_CountNothing() {
		var (gs, _, _) = Setup( "1T@2" );
		var sut = new EffectTally();

		sut.Observe( gs );
		sut.Observe( gs );

		sut.Sum.ShouldAllBe( x => x == 0 );
	}
}
