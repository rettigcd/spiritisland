namespace SpiritIsland.Tests.Major;

/// <summary>
/// Solo-game behaviour of Entwined Power. In a solo game the target is the playing spirit, so it makes both the "target
/// keeps one" pick and the "take one they did not keep" pick. With the threshold (2 water, 4 plant) each spirit gains 3
/// Energy and may gift the other 1 power from hand.
/// </summary>
public class EntwinedPower_Tests {

	const string Threshold = "2 water,4 plant";
	const string GiftPrompt = "Select gift for ";

	static (SoloGameState gs, Spirit spirit) NewGame( bool thresholdMet ) {
		var gs = new SoloGameState();
		gs.InitMinorDeck();
		gs.InitMajorDeck();
		Spirit spirit = gs.Spirit;
		spirit.Energy = 0;
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( Threshold ) )
				spirit.Elements[el] = count;
		return (gs, spirit);
	}

	static Task When_Playing( Spirit spirit, Action<VirtualUser> userActions )
		=> PlayAsync( spirit ).AwaitUser( userActions ).ShouldComplete( "Entwined Power" );

	static async Task PlayAsync( Spirit spirit ) {
		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		await EntwinedPower.ActAsync( spirit.Target( spirit ) );
	}

	#region Without the threshold

	[Fact]
	public async Task TargetGainsAPowerCard_AndSelfGainsOneOfTheRejectedCards() {
		var (gs, spirit) = NewGame( thresholdMet: false );
		int handSize = spirit.Hand.Count;

		await When_Playing( spirit, user => {
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard(); // the target keeps one
			user.SelectMinorPowerCard(); // self takes one that the target did not keep
		} );

		spirit.Hand.Count.ShouldBe( handSize + 2 );
		spirit.Hand.Distinct().Count().ShouldBe( spirit.Hand.Count ); // not the same card twice
	}

	[Fact]
	public async Task WithoutTheThreshold_NoEnergyIsGained_AndNoGiftIsOffered() {
		var (_, spirit) = NewGame( thresholdMet: false );
		spirit.Energy = 1;

		await When_Playing( spirit, user => {
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
			user.SelectMinorPowerCard();
		} );

		spirit.Energy.ShouldBe( 1 );
	}

	[Fact]
	public async Task ThePlayerCanDrawFromTheMajorDeck() {
		var (gs, spirit) = NewGame( thresholdMet: false );
		int handSize = spirit.Hand.Count;

		await When_Playing( spirit, user => {
			user.SelectsMajorDeck();
			user.SelectMajorPowerCard(); // the target keeps one
			user.SelectCardToForget(); // drawing a major means forgetting a card
			user.SelectMajorPowerCard(); // self takes one that the target did not keep
		} );

		spirit.Hand.Count.ShouldBe( handSize + 1 ); // +2 drawn, -1 forgotten
	}

	#endregion Without the threshold

	#region With the threshold

	[Fact]
	public async Task WithTheThreshold_EachSpiritGains3Energy_AndMayGiftACard() {
		var (_, spirit) = NewGame( thresholdMet: true );
		int handSize = spirit.Hand.Count;

		await When_Playing( spirit, user => {
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
			user.SelectMinorPowerCard();
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.NextDecision.HasPrompt( GiftPrompt + spirit.SpiritName ).ChooseFirst(); // self gifts to the target
			user.NextDecision.HasPrompt( GiftPrompt + spirit.SpiritName ).ChooseFirst(); // the target gifts to self
		} );

		spirit.Energy.ShouldBe( 6 ); // solo: self and the target are the same spirit, so it gains 3 twice
		spirit.Hand.Count.ShouldBe( handSize + 2 ); // gifting to yourself changes nothing
	}

	[Fact]
	public async Task EachSpiritMayDeclineToGift() {
		var (_, spirit) = NewGame( thresholdMet: true );
		int handSize = spirit.Hand.Count;

		await When_Playing( spirit, user => {
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
			user.SelectMinorPowerCard();
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.NextDecision.HasPrompt( GiftPrompt + spirit.SpiritName ).Choose( "Done" );
			user.NextDecision.HasPrompt( GiftPrompt + spirit.SpiritName ).Choose( "Done" );
		} );

		spirit.Hand.Count.ShouldBe( handSize + 2 );
	}

	#endregion With the threshold



}
