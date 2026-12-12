#nullable enable
using SpiritIsland.JaggedEarth;

namespace SpiritIsland.Tests.Minor;

/// <summary>
/// Sunset's Fire Flows Across the Land: "You may pay 1 Energy to deal 1 Damage in an adjacent land."
/// Found by the self-play runner (Lightning, mc:10:rules3): with no Invader in an adjacent land, paying took the Energy
/// and then threw choosing an Invader.
/// </summary>
public class SunsetsFireFlowsAcrossTheLand_Tests {

	[Fact]
	public async Task NoAdjacentInvaders_DoesNotOfferToPay() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		Space land = gs.Board[5].ScopeSpace;
		foreach( Space s in land.Adjacent_Existing ) s.Given_ClearTokens();
		land.Given_InitSummary( "1E@1" );
		spirit.Energy = 3;

		await SunsetsFireFlowsAcrossTheLand.ActAsync( spirit.Target( land ) ).AwaitUser( user => {
			user.NextDecision.HasPrompt( "Damage (1 remaining)" ).Choose( "E@1 on A5" );
			// Then: no offer to pay (nothing adjacent to damage)
		} ).ShouldComplete();

		spirit.Energy.ShouldBe( 3 );
		land.Sum( Human.Explorer ).ShouldBe( 0 );
	}
}
