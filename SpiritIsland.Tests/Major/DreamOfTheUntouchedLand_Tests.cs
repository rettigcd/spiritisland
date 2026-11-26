namespace SpiritIsland.Tests.Major;

/// <summary>
/// Dream of the Untouched Land: "Remove up to 3 Blight and up to 3 Health worth of Invaders. -If you have- 3 Moon, 2
/// Water, 3 Earth, 2 Plant: (Max. 1x/game) Add a random new Island Board next to target board. Ignore its Setup icons;
/// add 2 Beasts, 2 Wilds, 2 Badlands and up to 2 Presence (from any Spirits) anywhere on it. From now on, Build cards and
/// 'Each board / Each land' Adversary Actions skip 1 Board." Fast, from a Sacred Site.
/// </summary>
public class DreamOfTheUntouchedLand_Tests {

	const string PlacePrompt = "Select Presence to place";
	const string ThresholdPrompt = "Activate Element Threshold?";

	static (SoloGameState gs, Spirit spirit, Space target) NewGame( bool thresholdMet = true ) {
		var gs = new SoloGameState();
		Spirit spirit = gs.Spirit;
		gs.Initialize();
		Space target = gs.Board[5].ScopeSpace;
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( "3 moon,2 water,3 earth,2 plant" ) )
				spirit.Elements[el] = count;
		return (gs, spirit, target);
	}

	[Fact]
	public async Task WithTheThreshold_ABoardIsAdded_WithTokensAndPresence() {
		var (gs, spirit, target) = NewGame();

		await TwoSpiritGame.Play( spirit, () => DreamOfTheUntouchedLand.ActAsync( spirit.Target( target ) ), user => {
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			foreach( string token in new[] { "Beast", "Beast", "Wilds", "Wilds", "Badlands", "Badlands" } )
				user.NextDecision.HasPrompt( $"Add {token} to:" ).ChooseFirst();
			user.NextDecision.HasPrompt( PlacePrompt ).Choose( "9 energy => F1" );
			user.NextDecision.HasPrompt( PlacePrompt ).Choose( "2 cardplay => F2" );
		} );

		gs.Island.Boards.Length.ShouldBe( 2 );
		Board added = gs.Island.Boards[1];
		added.Spaces.Sum( s => s.ScopeSpace.Beasts.Count ).ShouldBe( 2 );
		added.Spaces.Sum( s => s.ScopeSpace.Wilds.Count ).ShouldBe( 2 );
		added.Spaces.Sum( s => s.ScopeSpace.Sum( Token.Badlands ) ).ShouldBe( 2 );
		added.Spaces.Sum( s => s.ScopeSpace[spirit.Presence.Token] ).ShouldBe( 2 );
	}

	[Fact]
	public async Task WithoutTheThreshold_NoBoardIsAdded() {
		var (gs, spirit, target) = NewGame( thresholdMet: false );

		await TwoSpiritGame.Play( spirit, () => DreamOfTheUntouchedLand.ActAsync( spirit.Target( target ) ) ); // nothing to ask

		gs.Island.Boards.Length.ShouldBe( 1 );
	}

	[Fact]
	public async Task TheCard_RemovesUpTo3Blight_AndUpTo3HealthOfInvaders() {
		var (gs, spirit, target) = NewGame( thresholdMet: false );
		target.Given_HasTokens( "2B,1T@2,3E@1" );

		await TwoSpiritGame.Play( spirit, () => DreamOfTheUntouchedLand.ActAsync( spirit.Target( target ) ), user => {
			user.NextDecision.HasPrompt( "Remove up to 3 health of invaders." ).Choose( "T@2 on A5" );
			user.NextDecision.HasPrompt( "Remove up to 1 health of invaders." ).Choose( "E@1 on A5" );
		} );

		target.Blight.Count.ShouldBe( 0 );
		target.Sum( Human.Town ).ShouldBe( 0 );
		target.Sum( Human.Explorer ).ShouldBe( 2 ); // 3 health in all: the Town (2) and 1 Explorer
	}


}
