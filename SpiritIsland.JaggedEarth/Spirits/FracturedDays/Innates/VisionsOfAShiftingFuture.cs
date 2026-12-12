namespace SpiritIsland.JaggedEarth;
	
// !!! When we add Event Cards, add to this power

[InnatePower("Visions of a Shifting Future"), Slow, Yourself]
class VisionsOfAShiftingFuture {
	internal static readonly string[] textOptions = ["Shuffle with next top card."];
	internal static readonly string[] options = ["Shuffle with next top card.", "Move to bottom of deck."];

	[InnateTier("1 sun,2 moon,2 air","Look at the top card of either the Invader Deck or the Event Deck.  Return it, then shuffle that deck's top 2 cards.")]
	static public async Task Option1( Spirit self ) {
		var deck = GameState.Current.InvaderDeck.UnrevealedCards;
		if( deck.Count == 0 ) return; // no card left to look at (self-play, seed 35)
		InvaderCard topCard = deck[0];
		await self.SelectText(topCard.Code,textOptions,Present.Always);
		deck.RemoveAt(0);
		InsertIntoTop2( self, deck, topCard );
	}

	[InnateTier("2 sun,3 moon,2 air","Instead of returning-and-shuffling, you may put the card you looked at on the bottom of its deck.  You may not do this for cards specially placed during Setup.")]
	static public async Task Option2( Spirit self ) {
		var deck = GameState.Current.InvaderDeck.UnrevealedCards;
		if( deck.Count == 0 ) return; // no card left to look at
		InvaderCard topCard = deck[0];
		deck.RemoveAt(0);

		if( await self.UserSelectsFirstText(topCard.Code,options) )
			InsertIntoTop2( self, deck, topCard );
		else
			deck.Add(topCard);
	}

	static void InsertIntoTop2( Spirit spirit, List<InvaderCard> deck, InvaderCard topCard ) {
		int index = ((FracturedDaysSplitTheSky)spirit).OneOrTwo();
		deck.Insert( Math.Min( index, deck.Count ), topCard ); // the last card: nothing to shuffle it with (self-play, seeds 7 and 10)
	}

}