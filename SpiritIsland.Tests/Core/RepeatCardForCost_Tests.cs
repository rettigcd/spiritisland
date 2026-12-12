#nullable enable
namespace SpiritIsland.Tests.Core;

/// <summary>
/// Found by the self-play runner (Gift of Twinned Days and others): a card already repeated this turn is in the spirit's used
/// actions twice, so a second "Repeat Card for Cost" offered it twice and the choice threw "... appears multiple times".
/// </summary>
public class RepeatCardForCost_Tests {

	[Fact]
	public void ACardUsedTwice_IsOfferedOnce() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		ActionScope.Initialize( gs.RootScope );
		spirit.Energy = 10;
		PowerCard fast = spirit.Hand.First( c => c.CouldActivateDuring( Phase.Fast, spirit ) );
		spirit.MarkAsResolved( fast );
		spirit.MarkAsResolved( fast );

		new RepeatCardForCost().GetCardOptions( spirit, Phase.Fast ).ShouldBe( [fast] );
	}
}
