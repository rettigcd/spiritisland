namespace SpiritIsland.Tests.Minor;

/// <summary>
/// Gift of Power: "Gain a Minor Power Card." Slow, targets any spirit. Solo, the target is the playing spirit.
/// </summary>
public class GiftOfPower_Tests {

	[Fact]
	public async Task TheTarget_GainsAMinorPowerCard() {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		Spirit spirit = gs.Spirit;
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => GiftOfPower.ActAsync( spirit.Target( spirit ) ), user => user.SelectMinorPowerCard() );

		spirit.Hand.Count.ShouldBe( hand + 1 );
	}


}
