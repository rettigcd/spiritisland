using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Spirits.DancesNS;

/// <summary>
/// Exaltation of Echoed Steps (Dances): "Target Spirit may Push 1 Presence, Bringing up to 1 Explorer/Town/Dahan/Beast.
/// You may do likewise." Slow, targets another spirit. Solo, the target is the playing spirit, so both parts are Self's.
/// </summary>
public class ExaltationOfEchoedSteps_Tests {

	const string PushPrompt = "Select Presence to push.";
	const string BringPrompt = "Bring up to (1)";

	static string PushOption( Spirit spirit, Space from, Space to ) => $"{( (IOption)spirit.Presence.Token ).Text} on {from.SpaceSpec.Label} => {to.SpaceSpec.Label}";

	/// <summary> A spirit with 2 presence on the hub (which has 1 Explorer) and 1 on another land far away. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub, Space neighbor) NewGame() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 2 );
		hub.Given_HasTokens( "1E@1" );
		gs.Board[8].ScopeSpace.Init( spirit.Presence.Token, 1 );
		Space neighbor = hub.Adjacent_Existing.First( s => !s.SpaceSpec.IsOcean && s != gs.Board[8].ScopeSpace );
		return (gs, spirit, hub, neighbor);
	}

	[Fact]
	public async Task TheTarget_PushesAPresence_BringingAnExplorer() {
		var (_, spirit, hub, neighbor) = NewGame();
		int explorers = neighbor.Sum( Human.Explorer );

		await TwoSpiritGame.Play( spirit, () => ExaltationOfEchoedSteps.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PushPrompt ).Choose( PushOption( spirit, hub, neighbor ) ); // as the target
			user.NextDecision.HasPrompt( BringPrompt ).Choose( $"E@1 on {hub.SpaceSpec.Label} => {neighbor.SpaceSpec.Label}" );
			user.NextDecision.HasPrompt( PushPrompt ).Choose( "Done" ); // as the player
		} );

		hub[spirit.Presence.Token].ShouldBe( 1 );
		neighbor[spirit.Presence.Token].ShouldBe( 1 );
		hub.Sum( Human.Explorer ).ShouldBe( 0 );
		neighbor.Sum( Human.Explorer ).ShouldBe( explorers + 1 );
	}

	[Fact]
	public async Task TheTarget_MayBringNothing() {
		var (_, spirit, hub, neighbor) = NewGame();

		await TwoSpiritGame.Play( spirit, () => ExaltationOfEchoedSteps.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PushPrompt ).Choose( PushOption( spirit, hub, neighbor ) );
			user.NextDecision.HasPrompt( BringPrompt ).Choose( "Done" );
			user.NextDecision.HasPrompt( PushPrompt ).Choose( "Done" );
		} );

		neighbor[spirit.Presence.Token].ShouldBe( 1 );
		hub.Sum( Human.Explorer ).ShouldBe( 1 );
	}

	[Fact]
	public async Task EitherPart_MayPushNothing() {
		var (_, spirit, hub, _) = NewGame();

		await TwoSpiritGame.Play( spirit, () => ExaltationOfEchoedSteps.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PushPrompt ).Choose( "Done" );
			user.NextDecision.HasPrompt( PushPrompt ).Choose( "Done" );
		} );

		hub[spirit.Presence.Token].ShouldBe( 2 );
	}

	[Fact]
	public async Task TargetingYourself_ThePlayerPushesToo_AfterTheTarget() {
		var (_, spirit, hub, neighbor) = NewGame();

		await TwoSpiritGame.Play( spirit, () => ExaltationOfEchoedSteps.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PushPrompt ).Choose( PushOption( spirit, hub, neighbor ) ); // as the target
			user.NextDecision.HasPrompt( BringPrompt ).Choose( "Done" );
			user.NextDecision.HasPrompt( PushPrompt ).Choose( PushOption( spirit, hub, neighbor ) ); // as the player
			user.NextDecision.HasPrompt( BringPrompt ).Choose( "Done" );
		} );

		hub[spirit.Presence.Token].ShouldBe( 0 );
		neighbor[spirit.Presence.Token].ShouldBe( 2 );
	}


}
