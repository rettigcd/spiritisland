namespace SpiritIsland.Tests.Spirits.Lightning;

/// <summary>
/// Exaltation of the Storm-Wind (Lightning innate, Fast, targets another spirit), tier 4: "You and target Spirit may each
/// Push up to 2 Explorers from one of your respective lands." Solo, the target is the playing spirit, so both parts are
/// Self's.
/// </summary>
public class ExaltationOfTheStormWind_Tests {

	const string LandPrompt = "Select space to Push up to 2 Explorers";

	/// <summary> A spirit with presence on the hub, which has some Explorers (3). </summary>
	static (SoloGameState gs, Spirit spirit, Space hub, Space neighbor) NewGame( int explorers = 3 ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		hub.Given_HasTokens( $"{explorers}E@1" );
		Space neighbor = hub.Adjacent_Existing.First( s => !s.SpaceSpec.IsOcean );
		return (gs, spirit, hub, neighbor);
	}

	[Fact]
	public async Task TheTarget_PushesUpTo2Explorers_AndSoDoesThePlayer() {
		var (_, spirit, hub, neighbor) = NewGame();
		int explorers = neighbor.Sum( Human.Explorer );
		string push = $"E@1 on {hub.SpaceSpec.Label} => {neighbor.SpaceSpec.Label}";

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheStormWind.Push2Explorers( spirit.Target( spirit ) ), user => {
			// as the target
			user.NextDecision.HasPrompt( LandPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( "Push up to (2)" ).Choose( push );
			user.NextDecision.HasPrompt( "Push up to (1)" ).Choose( push );
			// as the player (only 1 Explorer is left to push)
			user.NextDecision.HasPrompt( LandPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( "Push up to (1)" ).Choose( "Done" );
		} );

		hub.Sum( Human.Explorer ).ShouldBe( 1 );
		neighbor.Sum( Human.Explorer ).ShouldBe( explorers + 2 );
	}

	[Fact]
	public async Task TargetingYourself_BothPartsAreYours_SoUpTo4ExplorersCanBePushed() {
		var (_, spirit, hub, neighbor) = NewGame( explorers: 4 );
		int explorers = neighbor.Sum( Human.Explorer );
		string push = $"E@1 on {hub.SpaceSpec.Label} => {neighbor.SpaceSpec.Label}";

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheStormWind.Push2Explorers( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( LandPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( "Push up to (2)" ).Choose( push );
			user.NextDecision.HasPrompt( "Push up to (1)" ).Choose( push );
			user.NextDecision.HasPrompt( LandPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( "Push up to (2)" ).Choose( push );
			user.NextDecision.HasPrompt( "Push up to (1)" ).Choose( push );
		} );

		hub.Sum( Human.Explorer ).ShouldBe( 0 );
		neighbor.Sum( Human.Explorer ).ShouldBe( explorers + 4 );
	}

	[Fact]
	public async Task EitherPart_MayPushNothing() {
		var (_, spirit, hub, _) = NewGame();

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheStormWind.Push2Explorers( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( LandPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( "Push up to (2)" ).Choose( "Done" );
			user.NextDecision.HasPrompt( LandPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( "Push up to (2)" ).Choose( "Done" );
		} );

		hub.Sum( Human.Explorer ).ShouldBe( 3 );
	}


}
