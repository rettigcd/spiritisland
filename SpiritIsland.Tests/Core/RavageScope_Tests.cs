#nullable enable
namespace SpiritIsland.Tests.Core;

/// <summary>
/// A Ravage runs in its own Invader action scope, which must be disposed however the Ravage ends.
/// Found by the self-play runner (River, Manifest Incarnation): a Ravage a Power started and a stopper skipped returned without
/// disposing its scope, so the Power's own scope failed to dispose ("Error SI01: Disposing Spirit_Power ... but .Current is Invader").
/// </summary>
public class RavageScope_Tests {

	[Fact]
	public async Task AStoppedRavage_StartedByAPower_LeavesNoScopeBehind() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		ActionScope.Initialize( gs.RootScope );
		Space land = gs.Board[5].ScopeSpace;
		land.Given_ClearTokens();
		land.Given_HasTokens( "1T@2" );
		land.SkipRavage( "test" );

		await using( ActionScope power = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit ) ) {
			await land.Ravage();
			ActionScope.Current.ShouldBe( power );
		}
	}
}
