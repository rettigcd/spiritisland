#nullable enable
using SpiritIsland.Agent;
using SpiritIsland.SelfPlay;

namespace SpiritIsland.Tests.SelfPlay;

/// <summary> Which lands a card could target, and what is there (docs/self-play/features.md, 1.8 and 5.1). </summary>
public class CardReach_Tests {

	static GameState NewGame() {
		var game = new AgentGame( new NewGameRequest( RiverSurges.Name, "A", 1, null, 0 ) );
		ActionScope.Initialize( game.GameState.RootScope );
		return game.GameState;
	}

	static double Get( double[] v, string name ) => v[Array.IndexOf( CardReach.Names, name )];

	/// <summary> A card in River's hand that targets a land and can say where. </summary>
	static PowerCard LandCard( Spirit spirit )
		=> spirit.Hand.First( c => c.CanPreviewTargets && c.GetTargetSpirits( spirit ) is null && c.GetTargetSpaceOptions( spirit ).Result is { Length: > 0 } );

	[Fact]
	public void Targets_AreTheLandsTheEngineSaysTheCardCouldTarget() {
		GameState gs = NewGame();
		Spirit spirit = gs.Spirits.Single();
		PowerCard card = LandCard( spirit );
		Space[] expected = card.GetTargetSpaceOptions( spirit ).Result!;

		double[] v = CardReach.ForHand( gs )[card.Title];

		Get( v, "preview" ).ShouldBe( 1 );
		Get( v, "targets" ).ShouldBe( expected.Length );
	}

	[Fact]
	public void AReachableLandWithARavageDue_CountsAsUrgent_AndItsInvadersAsStrength() {
		GameState gs = NewGame();
		Spirit spirit = gs.Spirits.Single();
		foreach( InvaderSlot slot in gs.InvaderDeck.ActiveSlots ) slot.Cards.Clear();
		PowerCard card = LandCard( spirit );
		Space target = card.GetTargetSpaceOptions( spirit ).Result![0];
		target.Given_HasTokens( "1T@2" ); // (the board is left alone: emptying it would take the presence the card reaches from)
		gs.InvaderDeck.Ravage.Cards.Add( target.BuildInvaderCard() );

		double[] v = CardReach.ForHand( gs )[card.Title];

		Get( v, "urgent" ).ShouldBeGreaterThanOrEqualTo( 1 );
		Get( v, "ravage" ).ShouldBeGreaterThanOrEqualTo( 1 );
		Get( v, "strSum" ).ShouldBeGreaterThanOrEqualTo( 2 );
		Get( v, "urgentStr" ).ShouldBeGreaterThanOrEqualTo( 2 );
	}

	[Fact]
	public void ACardThatTargetsASpirit_ReachesOne() {
		GameState gs = NewGame();
		Spirit spirit = gs.Spirits.Single();
		PowerCard card = spirit.Hand.First( c => c.GetTargetSpirits( spirit ) is not null );

		CardReach.ForHand( gs )[card.Title].Take( 2 ).ShouldBe( [1, 1] );
	}
}
