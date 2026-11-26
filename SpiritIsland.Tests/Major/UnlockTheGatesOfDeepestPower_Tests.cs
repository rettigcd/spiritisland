namespace SpiritIsland.Tests.Major;

/// <summary>
/// Unlock the Gates of Deepest Power: "Target Spirit gains a Major Power by drawing 2 and keeping 1, without having to
/// Forget another Power Card. -If you have- 2 of every Element: Target Spirit may now play the Major Power they keep by
/// paying half its cost (round up) OR by Forgetting it at the end of turn." Fast, targets any spirit. Solo, the target is
/// the playing spirit.
/// </summary>
public class UnlockTheGatesOfDeepestPower_Tests {

	const string ThresholdPrompt = "Activate Element Threshold?";
	const string ActionPrompt = "Select action";
	const string NoAction = "No Action";

	static (SoloGameState gs, Spirit spirit) NewGame( bool thresholdMet, int energy = 20 ) {
		var gs = new SoloGameState();
		gs.InitMajorDeck();
		gs.InitMinorDeck();
		Spirit spirit = gs.Spirit;
		spirit.Energy = energy;
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( "2 sun,2 moon,2 fire,2 air,2 water,2 earth,2 plant,2 animal" ) )
				spirit.Elements[el] = count;
		return (gs, spirit);
	}

	[Fact]
	public async Task TheTarget_GainsAMajorPower_DrawingTwoAndKeepingOne_WithoutForgetting() {
		var (_, spirit) = NewGame( thresholdMet: false );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => UnlockTheGatesOfDeepestPower.ActAsync( spirit.Target( spirit ) ), user =>
			user.SelectMajorPowerCard() );

		spirit.Hand.Count.ShouldBe( hand + 1 ); // nothing forgotten
	}

	[Fact]
	public async Task WithTheThreshold_TheTargetMayPlayItByPayingHalfItsCost() {
		var (_, spirit) = NewGame( thresholdMet: true );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => UnlockTheGatesOfDeepestPower.ActAsync( spirit.Target( spirit ) ), user => {
			user.SelectMajorPowerCard();
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( ActionPrompt ).ChooseFirst(); // pay half
		} );

		spirit.InPlay.Count.ShouldBe( 1 );
		spirit.Hand.Count.ShouldBe( hand ); // gained and played
		int cost = spirit.InPlay.Single().Cost;
		spirit.Energy.ShouldBe( 20 - ( cost + cost % 2 ) / 2 );
	}

	[Fact]
	public async Task WithTheThreshold_TheTargetMayPlayItForFree_AndForgetItAtTheEndOfTheTurn() {
		var (gs, spirit) = NewGame( thresholdMet: true );

		await TwoSpiritGame.Play( spirit, () => UnlockTheGatesOfDeepestPower.ActAsync( spirit.Target( spirit ) ), user => {
			user.SelectMajorPowerCard();
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( $"Play [{spirit.Hand.Last().Title}] by forgetting it at end of turn" );
		} );
		PowerCard card = spirit.InPlay.Single();
		spirit.Energy.ShouldBe( 20 ); // free

		await gs.TriggerTimePasses();

		spirit.InPlay.ShouldNotContain( card );
		spirit.ForgottenCards.ShouldContain( card );
	}

	[Fact]
	public async Task WithTheThreshold_TheTargetMayDoNothingMore() {
		var (_, spirit) = NewGame( thresholdMet: true );
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => UnlockTheGatesOfDeepestPower.ActAsync( spirit.Target( spirit ) ), user => {
			user.SelectMajorPowerCard();
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( ActionPrompt ).Choose( NoAction );
		} );

		spirit.Hand.Count.ShouldBe( hand + 1 );
		spirit.InPlay.ShouldBeEmpty();
	}


}
