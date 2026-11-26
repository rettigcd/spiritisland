using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Spirits.WanderingVoiceNS;

/// <summary>
/// Turmoil's Touch (Wandering Voice): "Target Spirit may either pay 1 Energy or discard a Power Card (from hand) to Take
/// a Minor Power into their discard. You may do likewise." Slow, targets another spirit. Solo, the target is the playing
/// spirit, so both parts are Self's.
/// </summary>
public class TurmoilsTouch_Tests {

	const string ActionPrompt = "Select action";

	static (SoloGameState gs, Spirit spirit) NewGame( int energy ) {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		gs.Spirit.Energy = energy;
		return (gs, gs.Spirit);
	}

	const string PayOption = "Pay 1 Energy to Take a Minor Power into their discard.";
	const string DiscardOption = "Discard a Power Card to Take a Minor Power into their discard.";
	const string NoAction = "No Action";

	[Fact]
	public async Task TargetingYourself_PayingTwice_Costs2Energy_AndTakesTwoMinorPowersIntoTheDiscardPile() {
		var (_, spirit) = NewGame( energy: 5 );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => TurmoilsTouch.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ActionPrompt ).HasOptions( $"{PayOption},{DiscardOption},{NoAction}" ).Choose( PayOption ); // as the target
			user.SelectMinorPowerCard();
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( PayOption ); // as the player
			user.SelectMinorPowerCard();
		} );

		spirit.Energy.ShouldBe( 3 );
		spirit.DiscardPile.Count.ShouldBe( 2 );
		spirit.Hand.Count.ShouldBe( hand ); // they go straight to the discard pile
	}

	[Fact]
	public async Task DiscardingACardFromHand_TakesAMinorPowerIntoTheDiscardPile_AndThePlayerMayDoNothing() {
		var (_, spirit) = NewGame( energy: 5 );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => TurmoilsTouch.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( DiscardOption ); // as the target
			user.NextDecision.HasPrompt( "Select card to discard (1of1)" ).ChooseFirst();
			user.SelectMinorPowerCard();
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( NoAction ); // as the player
		} );

		spirit.Energy.ShouldBe( 5 );
		spirit.Hand.Count.ShouldBe( hand - 1 );
		spirit.DiscardPile.Count.ShouldBe( 2 ); // the discarded card and the Minor Power
	}

	[Fact]
	public async Task ChoosingNoAction_ForBothParts_DoesNothing() {
		var (_, spirit) = NewGame( energy: 5 );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => TurmoilsTouch.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( NoAction );
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( NoAction );
		} );

		spirit.Energy.ShouldBe( 5 );
		spirit.Hand.Count.ShouldBe( hand );
		spirit.DiscardPile.ShouldBeEmpty();
	}

	[Fact]
	public async Task WithoutEnergy_PayingIsNotOffered() {
		var (_, spirit) = NewGame( energy: 0 );

		await TwoSpiritGame.Play( spirit, () => TurmoilsTouch.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ActionPrompt ).HasOptions( $"{DiscardOption},{NoAction}" ).Choose( NoAction );
			user.NextDecision.HasPrompt( ActionPrompt ).HasOptions( $"{DiscardOption},{NoAction}" ).Choose( NoAction );
		} );
	}


}
