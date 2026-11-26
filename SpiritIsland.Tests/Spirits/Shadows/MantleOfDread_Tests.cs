namespace SpiritIsland.Tests.Spirits.ShadowsNS;

/// <summary>
/// Solo-game behaviour of Mantle of Dread. Playing solo, the target is the playing spirit. 2 Fear. Target Spirit may Push
/// 1 Explorer and 1 Town from a land where it has Presence.
/// </summary>
public class MantleOfDread_Tests {

	const string LandPrompt = "Select land to push 1 exploer & 1 town from";

	/// <summary> A spirit with presence on the hub, which has 1 Explorer and 1 Town. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub) NewGame( string invaders = "1E@1,1T@2" ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		hub.Given_HasTokens( invaders );
		return (gs, spirit, hub);
	}

	static Task When_Playing( Spirit spirit, Action<VirtualUser> userActions )
		=> PlayAsync( spirit ).AwaitUser( userActions ).ShouldComplete( "Mantle of Dread" );

	static async Task PlayAsync( Spirit spirit ) {
		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		await MantleOfDread.ActAsync( spirit.Target( spirit ) );
	}

	static int TotalFear( GameState gs ) => gs.Fear.ActivatedCards.Count * 4 + gs.Fear.EarnedFear;

	static int Invaders( IEnumerable<Space> lands ) => lands.Sum( s => s.InvaderTotal() );

	[Fact]
	public async Task Adds2Fear() {
		var (gs, spirit, _) = NewGame();
		int fear = TotalFear( gs );

		await When_Playing( spirit, user => user.NextDecision.HasPrompt( LandPrompt ).Choose( "Done" ) );

		TotalFear( gs ).ShouldBe( fear + 2 );
	}

	[Fact]
	public async Task PushesOneExplorerAndOneTown_FromALandWhereTheTargetHasPresence() {
		var (_, spirit, hub) = NewGame( "2E@1,2T@2" );
		Space destination = hub.Adjacent_Existing.First();
		int explorers = destination.Sum( Human.Explorer );
		int towns = destination.Sum( Human.Town );

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( LandPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( "Push up to (2)" ).Choose( $"E@1 on {hub.SpaceSpec.Label} => {destination.SpaceSpec.Label}" );
			user.NextDecision.HasPrompt( "Push up to (1)" ).Choose( $"T@2 on {hub.SpaceSpec.Label} => {destination.SpaceSpec.Label}" );
		} );

		hub.Sum( Human.Explorer ).ShouldBe( 1 ); // one of each is left behind
		hub.Sum( Human.Town ).ShouldBe( 1 );
		destination.Sum( Human.Explorer ).ShouldBe( explorers + 1 );
		destination.Sum( Human.Town ).ShouldBe( towns + 1 );
	}

	[Fact]
	public async Task SayingDoneAtTheLand_PushesNothing() {
		var (_, spirit, hub) = NewGame();

		await When_Playing( spirit, user => user.NextDecision.HasPrompt( LandPrompt ).Choose( "Done" ) );

		hub.Sum( Human.Explorer ).ShouldBe( 1 ); // nothing pushed
		hub.Sum( Human.Town ).ShouldBe( 1 );
	}

	[Fact]
	public async Task ALandWithoutPresence_IsNotOffered() {
		var (_, spirit, hub) = NewGame();

		await When_Playing( spirit, user => user.NextDecision.HasPrompt( LandPrompt ).HasOptions( $"{hub.SpaceSpec.Label},Done" ).Choose( "Done" ) );
	}


}
