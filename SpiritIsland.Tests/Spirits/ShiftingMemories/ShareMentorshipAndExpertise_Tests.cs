namespace SpiritIsland.Tests.Spirits.ShiftingMemoryNS;

/// <summary>
/// Share Mentorship and Expertise (Shifting Memory innate, Fast, targets another spirit). Tier 1: put a Power Card from
/// your hand or discard into target Spirit's hand. Tier 2: target Spirit may play it now by paying its cost. Tier 3: and
/// may Repeat it once this turn by paying its cost. Tier 4: you also prepare 2 Elements. Solo, the target is the playing
/// spirit.
/// </summary>
public class ShareMentorshipAndExpertise_Tests {

	const string PutPrompt = "Put Power Card into target Spirit's hand.";

	static (SoloGameState gs, Spirit spirit, PowerCard card) NewGame( int energy = 10 ) {
		var gs = new SoloGameState();
		Spirit spirit = gs.Spirit;
		spirit.Energy = energy;
		PowerCard card = spirit.Hand.First();
		return (gs, spirit, card);
	}

	static string PlayPrompt( PowerCard card ) => $"Play {card.Title} now by paying {card.Cost} Energy?";

	[Fact]
	public async Task Tier2_TheTargetMayPlayTheCardNow_ByPayingItsCost() {
		var (_, spirit, card) = NewGame();

		await TwoSpiritGame.Play( spirit, () => ShareMentorshipAndExpertise.Option2( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PutPrompt ).Choose( card.Title );
			user.NextDecision.HasPrompt( PlayPrompt( card ) ).Choose( "Yes, play it!" );
		} );

		spirit.InPlay.ShouldContain( card );
		spirit.Hand.ShouldNotContain( card );
		spirit.Energy.ShouldBe( 10 - card.Cost );
	}

	[Fact]
	public async Task Tier2_TheTargetMayDecline_AndTheCardStaysInItsHand() {
		var (_, spirit, card) = NewGame();

		await TwoSpiritGame.Play( spirit, () => ShareMentorshipAndExpertise.Option2( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PutPrompt ).Choose( card.Title );
			user.NextDecision.HasPrompt( PlayPrompt( card ) ).Choose( "No thanks" );
		} );

		spirit.Hand.ShouldContain( card );
		spirit.InPlay.ShouldBeEmpty();
		spirit.Energy.ShouldBe( 10 );
	}

	[Fact]
	public async Task Tier3_IfThePlayerPlaysIt_TheTargetMayRepeatItByPayingAgain() {
		var (_, spirit, card) = NewGame();

		await TwoSpiritGame.Play( spirit, () => ShareMentorshipAndExpertise.Option3( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PutPrompt ).Choose( card.Title );
			user.NextDecision.HasPrompt( PlayPrompt( card ) ).Choose( "Yes, play it!" );
		} );

		spirit.GetAvailableActions( Phase.Fast ).OfType<RepeatSpecificCardForCost>().Count().ShouldBe( 1 );
	}

	[Fact]
	public async Task Tier3_IfTheTargetDoesNotPlayIt_ThereIsNoRepeat() {
		var (_, spirit, card) = NewGame();

		await TwoSpiritGame.Play( spirit, () => ShareMentorshipAndExpertise.Option3( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PutPrompt ).Choose( card.Title );
			user.NextDecision.HasPrompt( PlayPrompt( card ) ).Choose( "No thanks" );
		} );

		spirit.GetAvailableActions( Phase.Fast ).OfType<RepeatSpecificCardForCost>().ShouldBeEmpty();
	}

	[Fact]
	public async Task Tier4_ThePlayerAlsoPreparesTwoElements() {
		var spirit = new ShiftingMemoryOfAges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		spirit.Energy = 10;
		PowerCard card = spirit.Hand.First();
		int moon = spirit.PreparedElementMgr.PreparedElements[Element.Moon];
		int sun = spirit.PreparedElementMgr.PreparedElements[Element.Sun];

		await TwoSpiritGame.Play( spirit, () => ShareMentorshipAndExpertise.Option4( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PutPrompt ).Choose( card.Title );
			user.NextDecision.HasPrompt( PlayPrompt( card ) ).Choose( "No thanks" );
			user.NextDecision.HasPrompt( "Prepare Element (Prepare element from card.)" ).Choose( "Moon" ); // one of the card's Elements
			user.NextDecision.HasPrompt( "Prepare Element (Prepare any element.)" ).Choose( "Sun" );
		} );

		spirit.PreparedElementMgr.PreparedElements[Element.Moon].ShouldBe( moon + 1 );
		spirit.PreparedElementMgr.PreparedElements[Element.Sun].ShouldBe( sun + 1 );
	}


}
