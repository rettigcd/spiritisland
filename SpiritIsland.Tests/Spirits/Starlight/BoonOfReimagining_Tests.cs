namespace SpiritIsland.Tests.Spirits.StarlightNS;

/// <summary>
/// Boon of Reimagining (Starlight): "Target Spirit may Forget a Power Card from hand or discard. If they do, they draw 6
/// Minor Power Cards and gain 2 of them. If you target another Spirit, they gain 1 Energy." Slow, targets any spirit.
/// </summary>
public class BoonOfReimagining_Tests {

	const string ForgetPrompt = "Select power card to forget";

	[Fact]
	public async Task ForgettingACard_DrawsSixMinorPowerCards_AndGains2OfThem() {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		Spirit spirit = gs.Spirit;
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => BoonOfReimagining.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ForgetPrompt ).ChooseFirst();
			user.SelectMinorPowerCard();
			user.SelectMinorPowerCard();
		} );

		spirit.Hand.Count.ShouldBe( hand - 1 + 2 );
		spirit.ForgottenCards.Count.ShouldBe( 1 );
	}

	[Fact]
	public async Task SayingDone_ForgetsNothing_AndDrawsNothing() {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		Spirit spirit = gs.Spirit;
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => BoonOfReimagining.ActAsync( spirit.Target( spirit ) ), user => user.NextDecision.HasPrompt( ForgetPrompt ).Choose( "Done" ) );

		spirit.Hand.Count.ShouldBe( hand );
	}

	[Fact]
	public async Task TargetingYourself_GivesNoEnergy() {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		Spirit spirit = gs.Spirit;
		spirit.Energy = 4;

		await TwoSpiritGame.Play( spirit, () => BoonOfReimagining.ActAsync( spirit.Target( spirit ) ), user => user.NextDecision.HasPrompt( ForgetPrompt ).Choose( "Done" ) );

		spirit.Energy.ShouldBe( 4 );
	}


}
