using SpiritIsland.Horizons;

namespace SpiritIsland.Tests.Spirits.EyesWatchNS;

/// <summary>
/// Boon of Watchful Guarding (Eyes Watch): "In one of Target Spirit's lands, Defend 4. Target Spirit may pay 1 Energy to
/// instead Defend 8." Fast, targets any spirit. Solo, the target is the playing spirit.
/// </summary>
public class BoonOfWatchfulGuarding_Tests {

	const string LandPrompt = "Defend 4 in";
	const string PayPrompt = "Pay 1 Energy to defend an additional 4?";

	static (SoloGameState gs, Spirit spirit, Space hub) NewGame( int energy ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		spirit.Energy = energy;
		return (gs, spirit, hub);
	}

	[Fact]
	public async Task Defends4InOneOfTheTargetsLands() {
		var (_, spirit, hub) = NewGame( energy: 0 );

		await TwoSpiritGame.Play( spirit, () => BoonOfWatchfulGuarding.ActAsync( spirit.Target( spirit ) ),
			user => user.NextDecision.HasPrompt( LandPrompt ).Choose( hub.SpaceSpec.Label ) ); // no Energy: no offer to pay

		hub.Defend.Count.ShouldBe( 4 );
	}

	[Fact]
	public async Task TheTarget_MayPay1EnergyToDefend8Instead() {
		var (_, spirit, hub) = NewGame( energy: 3 );

		await TwoSpiritGame.Play( spirit, () => BoonOfWatchfulGuarding.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( LandPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( PayPrompt ).Choose( "Yes, defend 8 total." );
		} );

		hub.Defend.Count.ShouldBe( 8 );
		spirit.Energy.ShouldBe( 2 );
	}

	[Fact]
	public async Task TheTarget_MayDeclineToPay() {
		var (_, spirit, hub) = NewGame( energy: 3 );

		await TwoSpiritGame.Play( spirit, () => BoonOfWatchfulGuarding.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( LandPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( PayPrompt ).Choose( "No thank you" );
		} );

		hub.Defend.Count.ShouldBe( 4 );
		spirit.Energy.ShouldBe( 3 );
	}


}
