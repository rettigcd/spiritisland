using SpiritIsland.FeatherAndFlame;

namespace SpiritIsland.Tests.Spirits.SerpentNS;

/// <summary>
/// Gift of the Primordial Deeps (Serpent): "Target Spirit gains a Minor Power. Target Spirit chooses to either: Play it
/// immediately by paying its cost. -or- Gain 1 Moon and 1 Earth." Fast, targets another spirit (solo, the target is the
/// playing spirit).
/// </summary>
public class GiftOfThePrimordialDeeps_Tests {

	const string ActionPrompt = "Select action";
	const string PlayOption = "Play it immediately by paying its cost";
	const string ElementsOption = "Gains 1 moon and 1 earth";
	const string NoAction = "No Action";

	static (SoloGameState gs, Spirit spirit) NewGame( int energy ) {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		gs.Spirit.Energy = energy;
		return (gs, gs.Spirit);
	}

	[Fact]
	public async Task TheTarget_GainsAMinorPower_AndMayGain1MoonAnd1Earth() {
		var (_, spirit) = NewGame( energy: 20 );
		int hand = spirit.Hand.Count;
		int moon = spirit.Elements[Element.Moon];
		int earth = spirit.Elements[Element.Earth];

		await TwoSpiritGame.Play( spirit, () => GiftOfThePrimordialDeeps.ActAsync( spirit.Target( spirit ) ), user => {
			user.SelectMinorPowerCard();
			user.NextDecision.HasPrompt( ActionPrompt ).HasOptions( $"{PlayOption},{ElementsOption},{NoAction}" ).Choose( ElementsOption );
		} );

		spirit.Hand.Count.ShouldBe( hand + 1 );
		spirit.Elements[Element.Moon].ShouldBe( moon + 1 );
		spirit.Elements[Element.Earth].ShouldBe( earth + 1 );
	}

	[Fact]
	public async Task TheTarget_MayPlayTheNewCardByPayingItsCost() {
		var (_, spirit) = NewGame( energy: 20 );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => GiftOfThePrimordialDeeps.ActAsync( spirit.Target( spirit ) ), user => {
			user.SelectMinorPowerCard();
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( PlayOption );
		} );

		spirit.InPlay.Count.ShouldBe( 1 );
		spirit.Hand.Count.ShouldBe( hand ); // gained 1 and played it
		spirit.Energy.ShouldBe( 20 - spirit.InPlay.Single().Cost );
	}

	[Fact]
	public async Task TheTarget_MayDoNothingMore() {
		var (_, spirit) = NewGame( energy: 20 );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => GiftOfThePrimordialDeeps.ActAsync( spirit.Target( spirit ) ), user => {
			user.SelectMinorPowerCard();
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( NoAction );
		} );

		spirit.Hand.Count.ShouldBe( hand + 1 );
		spirit.InPlay.ShouldBeEmpty();
	}


}
