namespace SpiritIsland.Tests.Spirits.KeeperNS;

/// <summary>
/// Boon of Growing Power (Keeper): "Target Spirit gains a Power Card. If you target another Spirit, they also gain 1
/// Energy." Slow, targets any spirit. Solo, the target is the playing spirit, so there is no extra Energy.
/// </summary>
public class BoonOfGrowingPower_Tests {

	[Fact]
	public async Task TheTarget_GainsAPowerCard() {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		Spirit spirit = gs.Spirit;
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => BoonOfGrowingPower.ActAsync( spirit.Target( spirit ) ), user => {
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
		} );

		spirit.Hand.Count.ShouldBe( hand + 1 );
	}

	[Fact]
	public async Task TargetingYourself_GivesNoExtraEnergy() {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		Spirit spirit = gs.Spirit;
		spirit.Energy = 3;

		await TwoSpiritGame.Play( spirit, () => BoonOfGrowingPower.ActAsync( spirit.Target( spirit ) ), user => {
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
		} );

		spirit.Energy.ShouldBe( 3 );
	}


}
