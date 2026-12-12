namespace SpiritIsland.Tests.Spirits.FracturedDaysNS;

/// <summary> Visions of a Shifting Future: look at the top Invader card, return it, then shuffle the top 2. </summary>
public class VisionsOfAShiftingFuture_Tests {

	/// <summary> Self-play (seeds 7 and 10): with one card left there was nothing to shuffle it with, and returning it threw. </summary>
	[Fact]
	public async Task WithOneInvaderCardLeft_ItIsReturned() {
		var gs = new SoloGameState( new FracturedDaysSplitTheSky(), Boards.A );
		gs.InitMinorDeck();
		gs.InitMajorDeck();
		gs.Initialize();
		var spirit = (FracturedDaysSplitTheSky)gs.Spirit;
		List<InvaderCard> deck = gs.InvaderDeck.UnrevealedCards;
		deck.RemoveRange( 1, deck.Count - 1 );
		InvaderCard last = deck[0];

		var option1 = typeof( FracturedDaysSplitTheSky ).Assembly.GetType( "SpiritIsland.JaggedEarth.VisionsOfAShiftingFuture" )!
			.GetMethod( "Option1", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public )!;
		async Task Act() {
			await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
			for( int i = 0; i < 20; ++i ) { // OneOrTwo is random: make sure a 2 comes up
				await (Task)option1.Invoke( null, [spirit] )!;
			}
		}
		await Act().AwaitUser( user => { for( int i = 0; i < 20; ++i ) user.NextDecision.Choose( "Shuffle with next top card." ); } ).ShouldComplete( "Visions" );

		deck.ShouldBe( [last] );
	}

	/// <summary> Self-play (seed 35, look:64): with no Invader card left there is nothing to look at; it threw. </summary>
	[Theory]
	[InlineData( "Option1" )]
	[InlineData( "Option2" )]
	public async Task WithNoInvaderCardLeft_ItDoesNothing( string tier ) {
		var gs = new SoloGameState( new FracturedDaysSplitTheSky(), Boards.A );
		gs.InitMinorDeck();
		gs.InitMajorDeck();
		gs.Initialize();
		var spirit = (FracturedDaysSplitTheSky)gs.Spirit;
		gs.InvaderDeck.UnrevealedCards.Clear();

		var method = typeof( FracturedDaysSplitTheSky ).Assembly.GetType( "SpiritIsland.JaggedEarth.VisionsOfAShiftingFuture" )!
			.GetMethod( tier, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public )!;
		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		await (Task)method.Invoke( null, [spirit] )!;

		gs.InvaderDeck.UnrevealedCards.ShouldBeEmpty();
	}
}
