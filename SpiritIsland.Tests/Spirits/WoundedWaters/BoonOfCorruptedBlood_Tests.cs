using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Spirits.WoundedWatersNS;

/// <summary>
/// Boon of Corrupted Blood (Wounded Waters): "1 Damage in one of target Spirit's lands. If you target another Spirit, in
/// that land also: Destroy 1 of their Presence. 1 Damage. Gather 1 Beast." Fast, targets any spirit.
/// </summary>
public class BoonOfCorruptedBlood_Tests {

	const string SelfPrompt = "1 Damage";
	const string OtherPrompt = "2 Damage, Destroy Presence, Gather 1 Beast";

	/// <summary> The spirit has 2 presence on the hub, which has 3 Explorers; the land next to it has 1 Beast. </summary>
	static (Space hub, Space neighbor) Prepare( Board board, Spirit spirit ) {
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 2 );
		hub.Given_HasTokens( "3E@1" );
		Space neighbor = hub.Adjacent_Existing.First( s => !s.SpaceSpec.IsOcean );
		neighbor.Init( Token.Beast, 1 );
		return (hub, neighbor);
	}

	[Fact]
	public async Task TargetingYourself_Does1DamageInOneOfYourLands() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		var (hub, _) = Prepare( gs.Board, spirit );

		await TwoSpiritGame.Play( spirit, () => BoonOfCorruptedBlood.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( SelfPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( "Damage (1 remaining)" ).ChooseFirst();
		} );

		hub.Sum( Human.Explorer ).ShouldBe( 2 );
		hub[spirit.Presence.Token].ShouldBe( 2 ); // nothing destroyed
	}

	[Fact]
	public async Task TargetingYourself_MayDecline() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		var (hub, _) = Prepare( gs.Board, spirit );

		await TwoSpiritGame.Play( spirit, () => BoonOfCorruptedBlood.ActAsync( spirit.Target( spirit ) ), user =>
			user.NextDecision.HasPrompt( SelfPrompt ).Choose( "Done" ) );

		hub.Sum( Human.Explorer ).ShouldBe( 3 );
	}


}
