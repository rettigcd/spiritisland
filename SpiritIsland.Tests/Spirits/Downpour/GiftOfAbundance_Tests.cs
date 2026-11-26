using SpiritIsland.FeatherAndFlame;

namespace SpiritIsland.Tests.Spirits.DownpourNS;

/// <summary>
/// Gift of Abundance (Downpour): "Target Spirit either gains 2 Energy, or may Repeat one Power Card this turn by paying
/// its cost. Either you or target Spirit may add 1 DestroyedPresence to a Wetland where you have Presence." Fast, targets
/// another spirit. Solo, the target is the playing spirit.
/// </summary>
public class GiftOfAbundance_Tests {

	const string ActionPrompt = "Select action";
	const string GainOption = "Gain 2 Energy";
	const string RepeatOption = "Repeat Power card by Paying Cost";
	const string SpiritPrompt = "Select Spirit to add 1 Destroyed Presence to wetland";
	const string LandPrompt = "Restore 1 destroyed presence";

	/// <summary> A spirit with presence on a Wetland and 1 Destroyed Presence. </summary>
	static (Space wetland, Spirit spirit) SetUp( GameState gs, Spirit spirit ) {
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space wetland = gs.Island.Boards[0].Spaces.First( s => s.Is( Terrain.Wetland ) ).ScopeSpace;
		wetland.Init( spirit.Presence.Token, 1 );
		spirit.Presence.Destroyed.Count = 1;
		spirit.Energy = 1;
		return (wetland, spirit);
	}

	static (SoloGameState gs, Spirit spirit, Space wetland) NewSoloGame() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		var (wetland, _) = SetUp( gs, spirit );
		return (gs, spirit, wetland);
	}

	[Fact]
	public async Task TheTarget_MayGain2Energy_AndASpiritMayRestoreADestroyedPresenceToAWetland() {
		var (_, spirit, wetland) = NewSoloGame();

		await TwoSpiritGame.Play( spirit, () => GiftOfAbundance.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ActionPrompt ).HasOptions( $"{GainOption},{RepeatOption}" ).Choose( GainOption );
			user.NextDecision.HasPrompt( SpiritPrompt ).Choose( spirit.SpiritName );
			user.NextDecision.HasPrompt( LandPrompt ).Choose( wetland.SpaceSpec.Label );
		} );

		spirit.Energy.ShouldBe( 3 );
		wetland[spirit.Presence.Token].ShouldBe( 2 );
		spirit.Presence.Destroyed.Count.ShouldBe( 0 );
	}

	[Fact]
	public async Task TheTarget_MayInsteadRepeatAPowerCardByPayingItsCost() {
		var (_, spirit, wetland) = NewSoloGame();

		await TwoSpiritGame.Play( spirit, () => GiftOfAbundance.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( RepeatOption );
			user.NextDecision.HasPrompt( SpiritPrompt ).Choose( "Done" );
		} );

		spirit.Energy.ShouldBe( 1 );
		spirit.GetAvailableActions( Phase.Fast ).OfType<RepeatCardForCost>().Count().ShouldBe( 1 );
		wetland[spirit.Presence.Token].ShouldBe( 1 ); // nobody restored a presence
	}

	[Fact]
	public async Task TheSpiritMayBeNobody() {
		var (_, spirit, wetland) = NewSoloGame();

		await TwoSpiritGame.Play( spirit, () => GiftOfAbundance.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( GainOption );
			user.NextDecision.HasPrompt( SpiritPrompt ).Choose( "Done" );
		} );

		spirit.Presence.Destroyed.Count.ShouldBe( 1 );
		wetland[spirit.Presence.Token].ShouldBe( 1 );
	}


}
