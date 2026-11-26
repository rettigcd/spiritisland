namespace SpiritIsland.Tests.Spirits.River;

/// <summary>
/// Boon of Sunshine's Promise (River's Sunshine aspect innate, Fast, targets another spirit), tier 3: "Target Spirit may
/// Remove 1 Blight from one of their lands with Dahan." Solo, the target is the playing spirit.
/// </summary>
public class BoonOfSunshinesPromise_Tests {

	const string BlightPrompt = "Select Blight to Remove";

	/// <summary> A spirit with presence on the hub, which has Blight and a Dahan. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub) NewGame( bool dahan = true ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		hub.Given_HasTokens( dahan ? "1D@2,2B" : "2B" );
		return (gs, spirit, hub);
	}

	[Fact]
	public async Task TheTarget_MayRemove1Blight_FromOneOfItsLandsWithDahan() {
		var (_, spirit, hub) = NewGame();

		await TwoSpiritGame.Play( spirit, () => BoonOfSunshinesPromise.RemoveBlightFromDahanLand( spirit.Target( spirit ) ), user =>
			user.NextDecision.HasPrompt( BlightPrompt ).Choose( $"Blight on {hub.SpaceSpec.Label}" ) );

		hub.Blight.Count.ShouldBe( 1 );
	}

	[Fact]
	public async Task TheTarget_MayDecline() {
		var (_, spirit, hub) = NewGame();

		await TwoSpiritGame.Play( spirit, () => BoonOfSunshinesPromise.RemoveBlightFromDahanLand( spirit.Target( spirit ) ), user =>
			user.NextDecision.HasPrompt( BlightPrompt ).Choose( "Done" ) );

		hub.Blight.Count.ShouldBe( 2 );
	}

	[Fact]
	public async Task WithoutDahanInTheLand_NothingCanBeRemoved() {
		var (_, spirit, hub) = NewGame( dahan: false );

		await TwoSpiritGame.Play( spirit, () => BoonOfSunshinesPromise.RemoveBlightFromDahanLand( spirit.Target( spirit ) ) ); // nothing offered

		hub.Blight.Count.ShouldBe( 2 );
	}


}
