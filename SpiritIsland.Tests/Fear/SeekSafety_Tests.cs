namespace SpiritIsland.Tests.Fear;

public class SeekSafety_Tests {

	/// <summary> Terror Level 1 pushes 1 Explorer, into a land with more Town/City. It used to push a second one, anywhere. </summary>
	[Fact]
	public async Task Level1_PushesOneExplorer_IntoMoreTowns() {
		var gs = new SoloGameState();
		foreach( Space s in gs.Spaces ) s.Given_ClearAll();
		Space a1 = gs.Board[1].ScopeSpace;
		Space a2 = gs.Board[2].ScopeSpace;
		a1.Given_InitSummary( "2E@1" );
		a2.Given_InitSummary( "1T@2" );

		await new SeekSafety().ActAsync( 1 ).AwaitUser( u => {
			u.NextDecision.HasPrompt( "Fear: Select land to push explorer from into more towns/cities" ).Choose( "A1" );
			u.NextDecision.Choose( "E@1 on A1 => A2" );
		} ).ShouldComplete( "Seek Safety" );

		a1.Summary.ShouldBe( "1E@1" );
		a2.Summary.ShouldBe( "1E@1,1T@2" );
	}
}
