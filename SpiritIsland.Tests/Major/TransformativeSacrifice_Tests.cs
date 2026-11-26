using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Major;

/// <summary>
/// Transformative Sacrifice: "Target Spirit may Remove up to 3 Presence. For each removed Presence, Take a Minor Power
/// and play it for free. -If you have- 2 Moon, 3 Fire, 2 Plant: Before taking cards, they may also Remove 1 presence from
/// their presence track to Take a Minor Power and play it." Fast, targets any spirit. Solo, the target is the playing
/// spirit.
/// </summary>
public class TransformativeSacrifice_Tests {

	const string ThresholdPrompt = "Activate Element Threshold?";
	const string DestroyPrompt = "Destroy up to 3 to Take Minor and Play it for free. (2147483647 remaining)";

	static string PresenceOnHub( Spirit spirit, Space hub ) => $"{( (IOption)spirit.Presence.Token ).Text} on {hub.SpaceSpec.Label}";

	/// <summary> A spirit with 4 presence on the hub and a minor deck. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub) NewGame( bool thresholdMet ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.InitMinorDeck();
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 4 );
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( "2 moon,3 fire,2 plant" ) )
				spirit.Elements[el] = count;
		return (gs, spirit, hub);
	}

	[Fact]
	public async Task TheTarget_DestroysPresence_ThenTakesAMinorPowerForEach_AndPlaysThemForFree() {
		var (_, spirit, hub) = NewGame( thresholdMet: false );
		int destroyed = spirit.Presence.Destroyed.Count;
		int energy = spirit.Energy = 10;

		await TwoSpiritGame.Play( spirit, () => TransformativeSacrifice.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( DestroyPrompt ).Choose( PresenceOnHub( spirit, hub ) );
			user.NextDecision.HasPrompt( DestroyPrompt ).Choose( PresenceOnHub( spirit, hub ) );
			user.NextDecision.HasPrompt( DestroyPrompt ).Choose( "Done" );
			user.SelectMinorPowerCard();
			user.SelectMinorPowerCard();
		} );

		hub[spirit.Presence.Token].ShouldBe( 2 );
		spirit.Presence.Destroyed.Count.ShouldBe( destroyed + 2 );
		spirit.InPlay.Count.ShouldBe( 2 );
		spirit.Energy.ShouldBe( energy ); // played for free
	}

	[Fact]
	public async Task TheTarget_MayDestroyNothing() {
		var (_, spirit, hub) = NewGame( thresholdMet: false );

		await TwoSpiritGame.Play( spirit, () => TransformativeSacrifice.ActAsync( spirit.Target( spirit ) ), user =>
			user.NextDecision.HasPrompt( DestroyPrompt ).Choose( "Done" ) );

		hub[spirit.Presence.Token].ShouldBe( 4 );
		spirit.InPlay.ShouldBeEmpty();
	}

	[Fact]
	public async Task WithTheThreshold_TheTargetMayAlsoRemoveAPresenceFromItsTrack_ForAnotherMinorPower() {
		var (_, spirit, hub) = NewGame( thresholdMet: true );

		await TwoSpiritGame.Play( spirit, () => TransformativeSacrifice.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( DestroyPrompt ).Choose( PresenceOnHub( spirit, hub ) );
			user.NextDecision.HasPrompt( DestroyPrompt ).Choose( "Done" );
			user.NextDecision.HasPrompt( Prompts.SelectPresenceTo( "remove from game for additional Minor." ) ).ChooseFirst();
			user.SelectMinorPowerCard();
			user.SelectMinorPowerCard();
		} );

		spirit.InPlay.Count.ShouldBe( 2 ); // 1 destroyed + 1 from the track
	}


}
