namespace SpiritIsland.Tests.Spirits.ManyMinds;

/// <summary>
/// Boon of Swarming Bedevilment: "For the rest of this turn, each of target Spirit's Presence grants Defend 1 in its land.
/// Target Spirit may Push up to 1 of their Presence."
/// </summary>
public class BoonOfSwarmingBedevilment_Tests {

	[Fact]
	public async Task TheTargetsPresence_GrantsDefend_NotTheCasters() {
		var (gs, self, target) = TwoSpiritGame.New();
		Space casterLand = gs.Island.Boards[0][1].ScopeSpace;
		Space targetLand = gs.Island.Boards[1][1].ScopeSpace;
		casterLand.Init( self.Presence.Token, 1 );
		targetLand.Init( target.Presence.Token, 2 );

		await TwoSpiritGame.Play( self, () => JaggedEarth.BoonOfSwarmingBedevilment.ActAsync( self.Target( target ) ),
			user => user.NextDecision.Choose( "Done" ), answers: target ); // the target doesn't push

		targetLand.Defend.Count.ShouldBe( 2 );
		casterLand.Defend.Count.ShouldBe( 0 );
	}

}
