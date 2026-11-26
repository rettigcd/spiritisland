namespace SpiritIsland.Tests.Spirits.ShiftingMemoryNS;

/// <summary>
/// Boon of Ancient Memories (Shifting Memory): "If you target yourself, gain a Minor Power. Otherwise: Target Spirit
/// gains a Power Card. If it's a Major Power, they may pay 2 Energy instead of Forgetting a Power Card." Slow, targets
/// any spirit.
/// </summary>
public class BoonOfAncientMemories_Tests {

	const string PayPrompt = "Pay for Major Card";

	[Fact]
	public async Task TargetingYourself_GainsAMinorPower() {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		Spirit spirit = gs.Spirit;
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => BoonOfAncientMemories.ActAsync( spirit.Target( spirit ) ), user => user.SelectMinorPowerCard() );

		spirit.Hand.Count.ShouldBe( hand + 1 );
	}


}
