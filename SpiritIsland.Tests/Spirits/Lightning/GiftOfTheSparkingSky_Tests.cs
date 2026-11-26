namespace SpiritIsland.Tests.Spirits.Lightning;

/// <summary>
/// Gift of the Sparking Sky (Lightning innate, Fast, targets any spirit). Tier 2: "Target Spirit gains a Minor Power."
/// Tier 3: "Target Spirit may play a Power Card by paying its cost." (Tier 1 gives no one a decision.) Solo, the target
/// is the playing spirit.
/// </summary>
public class GiftOfTheSparkingSky_Tests {

	static (SoloGameState gs, Spirit spirit) NewGame( int energy = 10 ) {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		gs.Spirit.Energy = energy;
		return (gs, gs.Spirit);
	}

	[Fact]
	public async Task Tier2_TheTargetGainsAMinorPower() {
		var (_, spirit) = NewGame();
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => GiftOfTheSparkingSky.GainMinor( spirit.Target( spirit ) ), user =>
			user.SelectMinorPowerCard() );

		spirit.Hand.Count.ShouldBe( hand + 1 );
	}

	[Fact]
	public async Task Tier3_TheTargetMayPlayAPowerCard_ByPayingItsCost() {
		var (_, spirit) = NewGame( energy: 10 );
		PowerCard card = spirit.Hand.First();

		await TwoSpiritGame.Play( spirit, () => GiftOfTheSparkingSky.PlayCardForCost( spirit.Target( spirit ) ), user =>
			user.NextDecision.HasPrompt( "Play power card ($10 / 1)" ).ChooseFirst() );

		spirit.InPlay.ShouldContain( card );
		spirit.Energy.ShouldBe( 10 - card.Cost );
	}

	[Fact]
	public async Task Tier3_TheTargetMayPlayNothing() {
		var (_, spirit) = NewGame( energy: 10 );

		await TwoSpiritGame.Play( spirit, () => GiftOfTheSparkingSky.PlayCardForCost( spirit.Target( spirit ) ), user =>
			user.NextDecision.HasPrompt( "Play power card ($10 / 1)" ).Choose( "Done" ) );

		spirit.InPlay.ShouldBeEmpty();
		spirit.Energy.ShouldBe( 10 );
	}


}
