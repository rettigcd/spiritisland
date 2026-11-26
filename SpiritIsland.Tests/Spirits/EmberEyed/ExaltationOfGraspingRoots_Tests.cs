using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Spirits.EmberEyed;

/// <summary>
/// Exaltation of Grasping Roots (Ember-Eyed): "Target Spirit may Add 1 Wilds in one of their lands. You may do likewise."
/// Slow, targets another spirit. Solo, the target is the playing spirit, so both parts are Self's.
/// </summary>
public class ExaltationOfGraspingRoots_Tests {

	const string WildsPrompt = "Select space to Add 1 Wilds.";

	/// <summary> A spirit with presence on 2 lands. </summary>
	static (SoloGameState gs, Spirit spirit, Space land1, Space land2) NewGame() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space land1 = gs.Board[5].ScopeSpace;
		Space land2 = gs.Board[8].ScopeSpace;
		land1.Init( spirit.Presence.Token, 1 );
		land2.Init( spirit.Presence.Token, 1 );
		return (gs, spirit, land1, land2);
	}

	[Fact]
	public async Task TargetingYourself_AddsWildsTwice_OnceAsTheTargetAndOnceAsThePlayer() {
		var (_, spirit, land1, land2) = NewGame();
		int wilds1 = land1.Wilds.Count;
		int wilds2 = land2.Wilds.Count;

		await TwoSpiritGame.Play( spirit, () => ExaltationOfGraspingRoots.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( WildsPrompt ).HasOptions( $"{land1.SpaceSpec.Label},{land2.SpaceSpec.Label}" ).Choose( land1.SpaceSpec.Label ); // as the target
			user.NextDecision.HasPrompt( WildsPrompt ).Choose( land2.SpaceSpec.Label ); // as the player
		} );

		land1.Wilds.Count.ShouldBe( wilds1 + 1 );
		land2.Wilds.Count.ShouldBe( wilds2 + 1 );
	}


}
