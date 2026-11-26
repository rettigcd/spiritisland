namespace SpiritIsland.Tests.Spirits.FracturedDaysNS;

/// <summary>
/// Solo-game behaviour of The Past Returns Again. Cost to use: N Time and N Energy (N = # of players), then swap the top
/// Invader card with a discard within 1 Invader Stage of it.
/// </summary>
public class ThePastReturnsAgain_Tests {

	const string CardName = "The Past Returns Again";
	const string Contribute = "Contribute Energy? (1 of 1 outstanding)";
	const string SelectSwapPrompt = "Select card to return to top of Invader deck";

	static (SoloGameState gs, FracturedDaysSplitTheSky spirit) NewGame() {
		var gs = new SoloGameState( new FracturedDaysSplitTheSky(), Boards.A );
		gs.InitMinorDeck();
		gs.InitMajorDeck();
		gs.Initialize();
		return (gs, (FracturedDaysSplitTheSky)gs.Spirit);
	}

	static Task When_PlayingTheCard( FracturedDaysSplitTheSky spirit, Action<VirtualUser> userActions = null )
		=> PlayAsync( spirit ).AwaitUser( userActions ?? (_ => { }) ).ShouldComplete( CardName );

	static async Task PlayAsync( FracturedDaysSplitTheSky spirit ) {
		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		PowerCard card = spirit.Hand.Single( c => c.Title == CardName );
		await card.ActivateAsync( spirit );
	}

	[Fact]
	public async Task PayingTheCost_TakesOneEnergyAndOneTime() {
		var (_, spirit) = NewGame();
		spirit.Energy = 3;
		int time = spirit.Time; // 1 in a one-board game

		await When_PlayingTheCard( spirit, user => {
			user.NextDecision.HasPrompt( Contribute ).Choose( "1" );
		} );

		spirit.Energy.ShouldBe( 2 );
		spirit.Time.ShouldBe( time - 1 );
	}

	[Fact]
	public async Task WithNoEnergy_NothingIsAskedAndNothingHappens() {
		var (_, spirit) = NewGame();
		spirit.Energy = 0;
		int time = spirit.Time;

		await When_PlayingTheCard( spirit ); // any prompt would fail the test

		spirit.Energy.ShouldBe( 0 );
		spirit.Time.ShouldBe( time );
	}

	[Fact]
	public async Task WithNoTimeLeft_NothingIsAskedAndNothingHappens() {
		var (_, spirit) = NewGame();
		spirit.Energy = 3;
		await When_PlayingTheCard( spirit, user => user.NextDecision.HasPrompt( Contribute ).Choose( "1" ) );
		spirit.Time.ShouldBe( 0 );
		spirit.Energy.ShouldBe( 2 );

		await When_PlayingTheCard( spirit ); // out of Time: any prompt would fail the test

		spirit.Energy.ShouldBe( 2 );
		spirit.Time.ShouldBe( 0 );
	}

	[Fact]
	public async Task SwapsTheTopExploreCardWithTheChosenDiscard() {
		var (gs, spirit) = NewGame();
		spirit.Energy = 3;
		InvaderDeck deck = gs.InvaderDeck;
		InvaderCard top = deck.Explore.Cards.First();
		InvaderCard discard = InvaderCard.Stage1( Terrain.Sands );
		deck.Discards.Add( discard );

		await When_PlayingTheCard( spirit, user => {
			user.NextDecision.HasPrompt( Contribute ).Choose( "1" );
			user.NextDecision.HasPrompt( SelectSwapPrompt ).Choose( discard );
		} );

		deck.Explore.Cards.First().ShouldBe( discard );
		deck.Discards.ShouldContain( top );
		deck.Discards.ShouldNotContain( discard );
	}

	[Fact]
	public async Task WithNothingToSwap_TheCostIsStillPaid() {
		var (gs, spirit) = NewGame();
		spirit.Energy = 3;
		gs.InvaderDeck.Discards.Clear();
		InvaderCard top = gs.InvaderDeck.Explore.Cards.First();

		await When_PlayingTheCard( spirit, user => user.NextDecision.HasPrompt( Contribute ).Choose( "1" ) );

		spirit.Energy.ShouldBe( 2 );
		gs.InvaderDeck.Explore.Cards.First().ShouldBe( top );
	}


}
