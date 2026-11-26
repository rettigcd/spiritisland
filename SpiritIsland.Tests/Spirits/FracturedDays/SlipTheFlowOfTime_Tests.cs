namespace SpiritIsland.Tests.Spirits.FracturedDaysNS;

/// <summary>
/// Slip the Flow of Time (Fractured Days innate, Fast, targets any spirit). Tier 1: target may resolve 1 Slow Power now.
/// Tier 2: target may Reclaim 1 Power Card from their discarded or played cards. Tier 3: target may play a Power Card by
/// paying its cost. Solo, the target is the playing spirit.
/// </summary>
public class SlipTheFlowOfTime_Tests {

	const string Name = "Slip the Flow of Time";

	static (SoloGameState gs, FracturedDaysSplitTheSky spirit) NewGame( string elements ) {
		var spirit = new FracturedDaysSplitTheSky();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.InitMinorDeck();
		gs.InitMajorDeck();
		gs.Initialize();
		spirit.Configure().Elements( elements );
		spirit.Energy = 10;
		return (gs, spirit);
	}

	const string RepeatPrompt = "Pay 1 Time to repeat power?";
	const string NoRepeat = "No, thank you.";

	[Fact]
	public async Task Tier2_TheTargetMayReclaimACardFromItsDiscardPile() {
		var (_, spirit) = NewGame( "2 sun,2 moon" );
		PowerCard card = spirit.Hand.First();
		spirit.Hand.Remove( card );
		spirit.DiscardPile.Add( card );

		await spirit.When_ResolvingInnate( Name, user => {
			user.NextDecision.HasPrompt( "Select card to reclaim." ).ChooseFirst();
			user.NextDecision.HasPrompt( RepeatPrompt ).Choose( NoRepeat );
		} );

		spirit.Hand.ShouldContain( card );
		spirit.DiscardPile.ShouldNotContain( card );
	}

	[Fact]
	public async Task Tier3_TheTargetMayPlayACardByPayingItsCost() {
		var (_, spirit) = NewGame( "3 sun,2 air" );
		int energy = spirit.Energy;

		await spirit.When_ResolvingInnate( Name, user => {
			user.NextDecision.HasPrompt( "Play power card ($10 / 1)" ).Choose( "Absolute Stasis $1 (Fast)" );
			user.NextDecision.HasPrompt( RepeatPrompt ).Choose( NoRepeat );
		} );

		spirit.InPlay.Count.ShouldBe( 1 );
		spirit.Energy.ShouldBe( energy - 1 );
	}

	[Fact]
	public async Task Tier1_TheTargetMayResolveASlowPowerNow() {
		var (gs, spirit) = NewGame( "3 moon,1 air" );
		gs.Phase = Phase.Fast;
		PowerCard slow = PowerCard.For( typeof( GiftOfPower ) );
		spirit.Hand.Add( slow );
		spirit.PlayCard( slow, 0 );
		int hand = spirit.Hand.Count;

		await spirit.When_ResolvingInnate( Name, user => {
			// (Resolving it is the existing ResolveOutOfPhaseAction: here we only check the target is offered the slow power.)
			user.NextDecision.HasPrompt( "Select action to make fast." ).HasOptions( "Gift of Power $0 (Slow),Done" ).Choose( "Done" );
			user.NextDecision.HasPrompt( RepeatPrompt ).Choose( NoRepeat );
		} );

		spirit.Hand.Count.ShouldBe( hand );
	}


}
