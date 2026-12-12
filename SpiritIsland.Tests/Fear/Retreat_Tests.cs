namespace SpiritIsland.Tests.Fear;

/// <summary>
/// "Push any number of Explorer/Town" (Retreat, Terror Level 3) pushes the pieces that are there: a piece pushed back
/// in (Confounding Mists on the land it went to) is not pushed again. Found by the self-play runner (Serpent seed 29,
/// look:32): the push went on for ever, each piece bouncing between the two lands.
/// </summary>
public class Retreat_Tests {

	[Fact]
	public async Task PushingAnyNumber_EndsWhenThePiecesComeBack() {
		var gs = new SoloGameState();
		Space a1 = gs.Board[1].ScopeSpace;
		Space a4 = gs.Board[4].ScopeSpace;
		a1.Given_InitSummary( "2E@1" );
		a4.Given_InitSummary( "" );
		a4.Adjust( new SpiritIsland.BranchAndClaw.ConfoundingMists.MistPusher( gs.Spirit ), 1 ); // pushes each arrival on

		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, gs.Spirit );
		await gs.Spirit.Target( a1.SpaceSpec ).PushUpTo( int.MaxValue, Human.Explorer ).AwaitUser( u => {
			for( int i = 0; i < 2; ++i ) {
				u.NextDecision.HasPrompt( $"Push up to ({2 - i})" ).Choose( "E@1 on A1 => A4" );
				u.NextDecision.HasPrompt( "Push (1)" ).Choose( "E@1 on A4 => A1" ); // the mists send it back
			}
		} ).ShouldComplete( "Push any number" );

		a1.Summary.ShouldBe( "2E@1" );
	}
}
