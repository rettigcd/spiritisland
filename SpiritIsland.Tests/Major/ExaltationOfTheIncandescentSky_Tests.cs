using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Major;

/// <summary>
/// Exaltation of the Incandescent Sky: "Target Spirit may play 1 Power Card by paying its cost, make up to 2 of their
/// Powers Fast this turn, and do 3 Damage in one of their lands. You may do likewise. -If you have- 3 sun, 3 fire, 4 air,
/// 2 water: In any 4 lands on the island, Skip 1 Invader Action. 5 fear (total)." Fast, targets another spirit. Solo, the
/// target is the playing spirit, so both parts are Self's.
/// </summary>
public class ExaltationOfTheIncandescentSky_Tests {

	const string PlayPrompt = "Play power card ($10 / 1)";
	const string DamageLandPrompt = "Do 3 Damage in land";
	const string ThresholdPrompt = "Activate Element Threshold?";

	/// <summary> A spirit with presence on the hub, which has 4 Explorers; 10 Energy. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub) NewGame( bool thresholdMet ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		hub.Given_HasTokens( "4E@1" );
		spirit.Energy = 10;
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( "3 sun,3 fire,4 air,2 water" ) )
				spirit.Elements[el] = count;
		return (gs, spirit, hub);
	}

	const string CardPrompt = "Select card to play";

	static int TotalFear( GameState gs ) => gs.Fear.ActivatedCards.Count * 4 + gs.Fear.EarnedFear;

	[Fact]
	public async Task TheTarget_MayPlayACard_MakeTwoPowersFast_AndDo3Damage_AndSoMayThePlayer() {
		var (_, spirit, hub) = NewGame( thresholdMet: false );

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheIncandescentSky.ActAsync( spirit.Target( spirit ) ), user => {
			// as the target
			user.NextDecision.HasPrompt( CardPrompt ).Choose( "Flash Floods $2 (Fast)" );
			user.NextDecision.HasPrompt( DamageLandPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( "Damage (3 remaining)" ).ChooseFirst();
			user.NextDecision.HasPrompt( "Damage (2 remaining)" ).ChooseFirst();
			user.NextDecision.HasPrompt( "Damage (1 remaining)" ).ChooseFirst();
			// as the player
			user.NextDecision.HasPrompt( CardPrompt ).Choose( "Done" );
			user.NextDecision.HasPrompt( DamageLandPrompt ).Choose( "Done" );
		} );

		spirit.InPlay.Count.ShouldBe( 1 );
		spirit.Energy.ShouldBe( 8 );
		hub.Sum( Human.Explorer ).ShouldBe( 1 );
		spirit.GetAvailableActions( Phase.Fast ).OfType<ResolveSlowDuringFast>().Count().ShouldBe( 4 ); // 2 for each part
	}

	[Fact]
	public async Task WithTheThreshold_TheyCanSkipAnInvaderActionInUpTo4Lands_AndThereAre5Fear() {
		var (gs, spirit, hub) = NewGame( thresholdMet: true );
		int fear = TotalFear( gs );

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheIncandescentSky.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( CardPrompt ).Choose( "Done" ); // as the target
			user.NextDecision.HasPrompt( DamageLandPrompt ).Choose( "Done" );
			user.NextDecision.HasPrompt( CardPrompt ).Choose( "Done" ); // as the player
			user.NextDecision.HasPrompt( DamageLandPrompt ).Choose( "Done" );
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( "Skip Invader Action (4 of 4)" ).Choose( "A1" );
			user.NextDecision.HasPrompt( "Skip Invader Action (3 of 4)" ).Choose( "A4" );
			user.NextDecision.HasPrompt( "Skip Invader Action (2 of 4)" ).Choose( "Done" );
		} );

		TotalFear( gs ).ShouldBe( fear + 5 );
		gs.Board[1].ScopeSpace.OfType<SkipAnyInvaderAction>().Sum( k => gs.Board[1].ScopeSpace[k] ).ShouldBe( 1 );
		gs.Board[4].ScopeSpace.OfType<SkipAnyInvaderAction>().Sum( k => gs.Board[4].ScopeSpace[k] ).ShouldBe( 1 );
	}

	[Fact]
	public async Task TheThreshold_NeedsThreeFire_TwoIsNotEnough() {
		var (gs, spirit, _) = NewGame( thresholdMet: false );
		foreach( var (el, count) in ElementStrings.Parse( "3 sun,2 fire,4 air,2 water" ) )
			spirit.Elements[el] = count;
		int fear = TotalFear( gs );

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheIncandescentSky.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( CardPrompt ).Choose( "Done" ); // as the target
			user.NextDecision.HasPrompt( DamageLandPrompt ).Choose( "Done" );
			user.NextDecision.HasPrompt( CardPrompt ).Choose( "Done" ); // as the player
			user.NextDecision.HasPrompt( DamageLandPrompt ).Choose( "Done" );
			// no threshold question: 2 Fire is not enough
		} );

		TotalFear( gs ).ShouldBe( fear );
	}


}
