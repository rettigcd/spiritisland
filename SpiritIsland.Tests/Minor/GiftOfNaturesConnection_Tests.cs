namespace SpiritIsland.Tests.Minor;

/// <summary>
/// Gift of Nature's Connection: "Target Spirit gains either 2 Energy or 2 of a single Element (their choice). If you
/// target another Spirit, you gain an Element of your choice." Fast, targets any spirit.
/// </summary>
public class GiftOfNaturesConnection_Tests {

	const string ActionPrompt = "Select action";
	const string EnergyOption = "Gain 2 energy";
	const string ElementOption = "Gain 2 of a single element";

	[Fact]
	public async Task TheTarget_MayGain2Energy() {
		var gs = new SoloGameState();
		Spirit spirit = gs.Spirit;
		spirit.Energy = 3;

		await TwoSpiritGame.Play( spirit, () => GiftOfNaturesConnection.ActAsync( spirit.Target( spirit ) ), user =>
			user.NextDecision.HasPrompt( ActionPrompt ).HasOptions( $"{EnergyOption},{ElementOption}" ).Choose( EnergyOption ) );

		spirit.Energy.ShouldBe( 5 );
	}

	[Fact]
	public async Task TheTarget_MayGain2OfASingleElement() {
		var gs = new SoloGameState();
		Spirit spirit = gs.Spirit;
		int fire = spirit.Elements[Element.Fire];

		await TwoSpiritGame.Play( spirit, () => GiftOfNaturesConnection.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( ElementOption );
			user.NextDecision.HasPrompt( "Gain 2 of single element" ).Choose( "Fire" );
		} );

		spirit.Elements[Element.Fire].ShouldBe( fire + 2 );
	}


}
