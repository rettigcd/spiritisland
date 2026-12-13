#nullable enable
using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Major;

/// <summary>
/// Bargain of Coursing Paths marks two lands; "after pieces are added or moved into the marked lands: move those pieces directly
/// to any 1 land." Found by the self-play runner: choosing each marked land as the other's destination bounced the pieces
/// between them forever (a stack overflow). Pieces this effect moves don't trigger it again.
/// </summary>
public class BargainOfCoursingPaths_Tests {

	static IToken NewMark( Spirit spirit ) {
		Type type = typeof( BargainOfCoursingPaths ).GetNestedType( "CoursingPaths", System.Reflection.BindingFlags.NonPublic )!;
		return (IToken)Activator.CreateInstance( type, spirit )!;
	}

	static (Spirit spirit, Space a5, Space a7, SoloGameState gs) TwoMarkedLands() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		Space a5 = gs.Board[5].ScopeSpace, a7 = gs.Board[7].ScopeSpace;
		a5.Given_ClearTokens();
		a7.Given_ClearTokens();
		IToken mark = NewMark( spirit );
		a5.Init( mark, 1 );
		a7.Init( mark, 1 );
		return (spirit, a5, a7, gs);
	}

	[Fact]
	public async Task PiecesAddedToAMarkedLand_AreMovedToTheChosenLand() {
		var (spirit, a5, _, gs) = TwoMarkedLands();
		Space a1 = gs.Board[1].ScopeSpace;
		int before = a1.Sum( Human.Explorer );

		await TwoSpiritGame.Play( spirit, () => a5.AddDefaultAsync( Human.Explorer, 1 ), user =>
			user.NextDecision.HasPrompt( "Coursing Paths: Move 1E@1 from A5 to:" ).Choose( "A1" ) );

		a5.Sum( Human.Explorer ).ShouldBe( 0 );
		a1.Sum( Human.Explorer ).ShouldBe( before + 1 );
	}

	[Fact]
	public async Task PiecesMovedIntoTheOtherMarkedLand_StayThere() {
		var (spirit, a5, a7, _) = TwoMarkedLands();

		await TwoSpiritGame.Play( spirit, () => a5.AddDefaultAsync( Human.Explorer, 1 ), user =>
			user.NextDecision.HasPrompt( "Coursing Paths: Move 1E@1 from A5 to:" ).Choose( "A7" ) );

		a5.Sum( Human.Explorer ).ShouldBe( 0 );
		a7.Sum( Human.Explorer ).ShouldBe( 1 );
	}

	/// <summary> Sweep Into the Sea pushed "while the land has an Explorer or Town", and Coursing Paths sent each one pushed
	/// into a marked land straight back, without asking again: it never ended (self-play, Finder seed 118). The pieces
	/// there when it resolves are pushed, once each. </summary>
	[Fact]
	public void SweepIntoTheSea_PiecesSentBackByAMark_AreNotPushedAgain() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		Space a8 = gs.Board[8].ScopeSpace;
		a8.Given_ClearTokens();
		a8.Given_InitSummary( "1E@1,1T@2" );
		IToken mark = NewMark( spirit );
		gs.Board[5].ScopeSpace.Init( mark, 1 ); // A8's lands nearer the Ocean
		gs.Board[6].ScopeSpace.Init( mark, 1 );

		Task play = Task.Run( () => TwoSpiritGame.Play( spirit, () => SpiritIsland.BranchAndClaw.SweepIntoTheSea.ActAsync( spirit.Target( a8 ) ), user => {
			user.NextDecision.HasPrompt( "Push explorer/town towards ocean" ).Choose( "A5" );
			user.NextDecision.HasPromptPrefix( "Coursing Paths: Move" ).Choose( "A8" );
		} ) );

		play.Wait( TimeSpan.FromSeconds( 10 ) ).ShouldBeTrue( "Sweep Into the Sea never finished" );
		a8.Summary.ShouldBe( "1E@1,1T@2" ); // sent back once, and left there
	}
}
