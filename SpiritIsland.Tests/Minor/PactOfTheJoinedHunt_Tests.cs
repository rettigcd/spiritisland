namespace SpiritIsland.Tests.Minor;

/// <summary>
/// Pact of the Joined Hunt: "Target Spirit Gathers 1 Dahan into one of their lands. 1 Damage in that land per Dahan
/// present." Slow, targets any spirit. Solo, the target is the playing spirit.
/// </summary>
public class PactOfTheJoinedHunt_Tests {

	const string LandPrompt = "Gather 1 dahan to";

	/// <summary> A spirit with presence on the hub (1 Dahan and 2 Explorers); the land next to it has 1 Dahan. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub, Space neighbor) NewGame() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		hub.Given_HasTokens( "1D@2,2E@1" );
		Space neighbor = hub.Adjacent_Existing.First( s => !s.SpaceSpec.IsOcean );
		neighbor.Given_HasTokens( "1D@2" );
		return (gs, spirit, hub, neighbor);
	}

	[Fact]
	public async Task GathersOneDahanIntoTheLand_AndDamagesInvadersOncePerDahanPresent() {
		var (_, spirit, hub, neighbor) = NewGame();

		await TwoSpiritGame.Play( spirit, () => PactOfTheJoinedHunt.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( LandPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( "Gather up to (1)" ).Choose( $"D@2 on {neighbor.SpaceSpec.Label} => {hub.SpaceSpec.Label}" );
			user.NextDecision.HasPrompt( "Damage (2 remaining)" ).ChooseFirst(); // 1 Damage per Dahan present (2)
			user.NextDecision.HasPrompt( "Damage (1 remaining)" ).ChooseFirst();
		} );

		hub.Dahan.CountAll.ShouldBe( 2 ); // gathered 1
		neighbor.Dahan.CountAll.ShouldBe( 0 );
		hub.Sum( Human.Explorer ).ShouldBe( 0 ); // 2 Damage (2 Dahan present) kills the 2 Explorers
	}

	[Fact]
	public async Task DecliningTheGather_StillDamagesOncePerDahanAlreadyThere() {
		var (_, spirit, hub, neighbor) = NewGame();

		await TwoSpiritGame.Play( spirit, () => PactOfTheJoinedHunt.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( LandPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( "Gather up to (1)" ).Choose( "Done" );
			user.NextDecision.HasPrompt( "Damage (1 remaining)" ).ChooseFirst(); // 1 Dahan present
		} );

		hub.Dahan.CountAll.ShouldBe( 1 );
		neighbor.Dahan.CountAll.ShouldBe( 1 );
		hub.Sum( Human.Explorer ).ShouldBe( 1 );
	}

	[Fact]
	public async Task TargetSpiritWithNoLands_DoesNothing() {
		// Found by the self-play runner: with no land to pick, the card threw a NullReferenceException.
		var (_, spirit, hub, _) = NewGame();
		hub.Init( spirit.Presence.Token, 0 );

		await TwoSpiritGame.Play( spirit, () => PactOfTheJoinedHunt.ActAsync( spirit.Target( spirit ) ), user => { } );

		hub.Sum( Human.Explorer ).ShouldBe( 2 );
	}


}
