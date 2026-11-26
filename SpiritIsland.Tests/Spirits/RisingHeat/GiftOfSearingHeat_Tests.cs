using SpiritIsland.Horizons;

namespace SpiritIsland.Tests.Spirits.RisingHeatNS;

/// <summary>
/// Gift of Searing Heat (Rising Heat): "Target Spirit gains 2 Energy --or-- Target Spirit may pay 1 Energy to do 1 Damage
/// in one of their lands." Fast, targets another spirit (solo, the target is the playing spirit).
/// </summary>
public class GiftOfSearingHeat_Tests {

	const string GainOption = "Gain 2 Energy.";
	const string DamageOption = "Pay 1 Energy to do 1 Damage in one of their lands.";

	/// <summary> A spirit with presence on the hub, which has 2 Explorers. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub) NewGame( int energy ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		hub.Given_HasTokens( "2E@1" );
		spirit.Energy = energy;
		return (gs, spirit, hub);
	}

	[Fact]
	public async Task TheTarget_MayGain2Energy() {
		var (_, spirit, _) = NewGame( energy: 3 );

		await TwoSpiritGame.Play( spirit, () => GiftOfSearingHeat.ActAsync( spirit.Target( spirit ) ), user =>
			user.NextDecision.HasPrompt( "Select action" ).HasOptions( $"{GainOption},{DamageOption}" ).Choose( GainOption ) );

		spirit.Energy.ShouldBe( 5 );
	}

	[Fact]
	public async Task TheTarget_MayPay1Energy_ToDo1DamageInALandWhereItHasPresence() {
		var (_, spirit, hub) = NewGame( energy: 3 );

		await TwoSpiritGame.Play( spirit, () => GiftOfSearingHeat.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( "Select action" ).Choose( DamageOption );
			user.NextDecision.HasPrompt( "Select space to 1 damage to Invaders" ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( "Damage (1 remaining)" ).ChooseFirst();
		} );

		spirit.Energy.ShouldBe( 2 );
		hub.Sum( Human.Explorer ).ShouldBe( 1 );
	}

	[Fact]
	public async Task WithoutEnergy_OnlyGainingEnergyIsPossible() {
		var (_, spirit, _) = NewGame( energy: 0 );

		await TwoSpiritGame.Play( spirit, () => GiftOfSearingHeat.ActAsync( spirit.Target( spirit ) ) ); // nothing to choose: no prompt

		spirit.Energy.ShouldBe( 2 );
	}


}
