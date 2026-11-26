namespace SpiritIsland.Tests.Major;

/// <summary>
/// Vanish Softly Away, Forgotten by All. With 3 Moon, 3 Air: "In any 2 lands with 4 or more Invaders: Remove 1 Invader."
/// Only the playing spirit decides, so the card needs no multi-spirit split.
/// </summary>
public class VanishSoftlyAway_Tests {

	const string ThresholdPrompt = "Activate Element Threshold?";
	const string PowerOption = "Select Power Option";
	const string RemovePrompt = "Remove (1)";
	const string SelectLand = "Select space to Remove 1 Explorer, Town or City";

	/// <summary>
	/// The target land is empty (so the first part of the power does nothing), then <paramref name="crowdedLands"/> lands
	/// with 4 Explorers, then one land with only 3.
	/// </summary>
	static (Spirit spirit, SpaceSpec target, SpaceSpec[] crowded, SpaceSpec sparse) NewGame( bool thresholdMet, int crowdedLands ) {
		var gs = new SoloGameState();
		Spirit spirit = gs.Spirit;
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( "3 moon,3 air" ) )
				spirit.Elements[el] = count;
		SpaceSpec[] lands = [.. gs.Board.Spaces.Where( s => !s.IsOcean )];
		SpaceSpec[] crowded = [.. lands.Skip( 1 ).Take( crowdedLands )];
		foreach( SpaceSpec land in crowded )
			land.Given_HasTokens( "4E@1" );
		SpaceSpec sparse = lands[crowdedLands + 1];
		sparse.Given_HasTokens( "3E@1" );
		return (spirit, lands[0], crowded, sparse);
	}

	static Task When_Playing( Spirit spirit, SpaceSpec target, Action<VirtualUser> userActions )
		=> PlayAsync( spirit, target ).AwaitUser( userActions ).ShouldComplete( "Vanish Softly Away" );

	static async Task PlayAsync( Spirit spirit, SpaceSpec target ) {
		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		await VanishSoftlyAwayForgottonByAll.ActAsync( spirit.Target( target ) );
	}

	static int Invaders( SpaceSpec land ) => land.ScopeSpace.InvaderTotal();

	[Fact]
	public async Task WithTheThreshold_RemovesOneInvaderFromEachOfTwoLandsThatHave4OrMore() {
		var (spirit, target, crowded, _) = NewGame( thresholdMet: true, crowdedLands: 3 );

		await When_Playing( spirit, target, user => {
			user.NextDecision.HasPrompt( PowerOption ).ChooseFirst(); // the empty target land: nothing to remove
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( SelectLand ).ChooseFirst();
			user.NextDecision.HasPrompt( RemovePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( SelectLand ).ChooseFirst();
			user.NextDecision.HasPrompt( RemovePrompt ).ChooseFirst();
		} );

		crowded.Select( Invaders ).OrderBy( n => n ).ToArray().ShouldBe( [3, 3, 4] ); // exactly 2 lands lost 1
	}

	[Fact]
	public async Task TheTwoLandsAreDifferent_AndLandsWithFewerThan4AreNotOffered() {
		var (spirit, target, crowded, sparse) = NewGame( thresholdMet: true, crowdedLands: 2 );

		await When_Playing( spirit, target, user => {
			user.NextDecision.HasPrompt( PowerOption ).ChooseFirst(); // the empty target land: nothing to remove
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( SelectLand ).HasOptions( $"{crowded[0].Label},{crowded[1].Label}" ).Choose( crowded[0].Label );
			user.NextDecision.HasPrompt( RemovePrompt ).ChooseFirst();
			// the land just picked is not offered again, nor is the land with only 3
			user.NextDecision.HasPrompt( SelectLand ).HasOptions( crowded[1].Label ).Choose( crowded[1].Label );
			user.NextDecision.HasPrompt( RemovePrompt ).ChooseFirst();
		} );

		crowded.Select( Invaders ).ShouldBe( [3, 3] );
		Invaders( sparse ).ShouldBe( 3 );
	}

	[Fact]
	public async Task WithoutTheThreshold_NoLandIsPicked() {
		var (spirit, target, crowded, _) = NewGame( thresholdMet: false, crowdedLands: 3 );

		await When_Playing( spirit, target, user => {
			user.NextDecision.HasPrompt( PowerOption ).ChooseFirst();
		} );

		crowded.Select( Invaders ).ShouldBe( [4, 4, 4] );
	}

}
