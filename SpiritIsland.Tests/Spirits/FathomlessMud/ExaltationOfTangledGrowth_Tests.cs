using SpiritIsland.Horizons;

namespace SpiritIsland.Tests.Spirits.FathomlessMudNS;

/// <summary>
/// Exaltation of Tangled Growth (Fathomless Mud): "Target Spirit may pay 1 Energy to gain a Power Card. You may pay 2
/// Energy to gain a Power Card." Slow, targets another spirit. Solo, the target is the playing spirit, so both parts are
/// Self's.
/// </summary>
public class ExaltationOfTangledGrowth_Tests {

	const string Pay1 = "Pay 1 energy to gain Power Card";
	const string Pay2 = "Pay 2 energy to gain Power Card";

	static (SoloGameState gs, Spirit spirit) NewGame( int energy ) {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		gs.Spirit.Energy = energy;
		return (gs, gs.Spirit);
	}

	static void GainsAMinorCard( VirtualUser user ) {
		user.SelectsMinorDeck();
		user.SelectMinorPowerCard();
	}

	[Fact]
	public async Task TargetingYourself_PayingBothParts_Costs3Energy_AndGains2PowerCards() {
		var (_, spirit) = NewGame( energy: 10 );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTangledGrowth.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( Pay1 ).Choose( "Yes" ); // as the target
			GainsAMinorCard( user );
			user.NextDecision.HasPrompt( Pay2 ).Choose( "Yes" ); // as the player
			GainsAMinorCard( user );
		} );

		spirit.Energy.ShouldBe( 7 );
		spirit.Hand.Count.ShouldBe( hand + 2 );
	}

	[Fact]
	public async Task EitherPart_MayBeDeclined() {
		var (_, spirit) = NewGame( energy: 10 );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTangledGrowth.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( Pay1 ).Choose( "No" );
			user.NextDecision.HasPrompt( Pay2 ).Choose( "No" );
		} );

		spirit.Energy.ShouldBe( 10 );
		spirit.Hand.Count.ShouldBe( hand );
	}

	[Fact]
	public async Task With1Energy_OnlyThe1EnergyPartIsOffered() {
		var (_, spirit) = NewGame( energy: 1 );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTangledGrowth.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( Pay1 ).Choose( "Yes" );
			GainsAMinorCard( user );
			// 0 Energy left: the 2 Energy part is not offered
		} );

		spirit.Energy.ShouldBe( 0 );
		spirit.Hand.Count.ShouldBe( hand + 1 );
	}


}
