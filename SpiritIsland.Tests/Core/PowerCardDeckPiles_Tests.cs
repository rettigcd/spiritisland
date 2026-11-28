namespace SpiritIsland.Tests.Core;

/// <summary>
/// The Major and Minor decks are cut into one pile per spirit. Each spirit draws from its own pile. There is one discard pile
/// for the whole deck, and a pile that runs short is refilled by shuffling that discard pile onto the bottoms of all the piles,
/// keeping them even.
/// </summary>
public class PowerCardDeckPiles_Tests {

	const int Seed = 7;

	/// <summary> Exactly 13 different Minor cards, so the piles of 3 spirits are 5, 4 and 4. </summary>
	static PowerCard[] ThirteenCards() => [.. typeof( RiversBounty ).ScanForMinors().Take( 13 )];

	static string Titles( IEnumerable<PowerCard> cards ) => cards.Select( c => c.Title ).Join( "," );

	/// <summary> The order a single-pile deck with this seed deals its cards, top first. </summary>
	static PowerCard[] OneDeckOrder( PowerCard[] cards ) => [.. new PowerCardDeck( cards, Seed, PowerType.Minor ).Flip( cards.Length )];

	[Fact]
	public void OnePile_DealsTheWholeShuffledDeck_AsBefore() {
		PowerCard[] cards = ThirteenCards();
		PowerCard[] shuffled = [.. cards];
		new Random( Seed ).Shuffle( shuffled );
		Array.Reverse( shuffled ); // the old deck was a Stack built from the shuffled array: its top was the last card

		Titles( new PowerCardDeck( cards, Seed, PowerType.Minor ).Flip( 13 ) ).ShouldBe( Titles( shuffled ) );
	}

	[Fact]
	public void ThreePiles_AreConsecutiveThirdsOfTheDeck_TheFirstSeatsGetTheExtraCards() {
		PowerCard[] cards = ThirteenCards();
		PowerCard[] order = OneDeckOrder( cards );
		var deck = new PowerCardDeck( cards, Seed, PowerType.Minor, 3 );

		Titles( deck.Flip( 5, seat: 0 ) ).ShouldBe( Titles( order[0..5] ) );
		Titles( deck.Flip( 4, seat: 1 ) ).ShouldBe( Titles( order[5..9] ) );
		Titles( deck.Flip( 4, seat: 2 ) ).ShouldBe( Titles( order[9..13] ) );
	}

	[Fact]
	public void WhatASpiritDraws_DoesNotDependOnWhatTheOthersDrew() {
		PowerCard[] cards = ThirteenCards();
		PowerCard[] order = OneDeckOrder( cards );
		var deck = new PowerCardDeck( cards, Seed, PowerType.Minor, 3 );

		deck.Flip( 4, seat: 2 ); // the last seat draws first
		deck.Flip( 2, seat: 1 );

		Titles( deck.Flip( 3, seat: 0 ) ).ShouldBe( Titles( order[0..3] ) );
	}

	[Fact]
	public void APileThatRunsShort_IsRefilledFromTheDiscards_OntoTheSmallestPilesFirst() {
		PowerCard[] cards = [.. typeof( RiversBounty ).ScanForMinors().Take( 12 )];
		var deck = new PowerCardDeck( cards, Seed, PowerType.Minor, 3 ); // 4, 4, 4
		List<PowerCard> mine = deck.Flip( 4, seat: 0 );
		deck.Discard( mine );            // seat 0: empty pile, 4 discards
		deck.Flip( 2, seat: 1 );         // seat 1: 2 cards left; seat 2: 4 cards

		PowerCard first = deck.Flip( 1, seat: 0 )[0]; // refill: the 4 discards are dealt onto piles of 0, 2 and 4: 3, 3 and 4 cards

		mine.Select( c => c.Title ).ShouldContain( first.Title );
		deck.Flip( 2, seat: 0 ).Count.ShouldBe( 2 ); // 3 - 1 = 2 left on seat 0
		deck.Flip( 3, seat: 1 ).Count.ShouldBe( 3 );
		deck.Flip( 4, seat: 2 ).Count.ShouldBe( 4 );
		Should.Throw<InvalidOperationException>( () => deck.Flip( 1, seat: 2 ) );
	}

	[Fact]
	public void ARefill_IsTheSameEveryTime_ForTheSameSeed() {
		string Run() {
			var deck = new PowerCardDeck( ThirteenCards(), Seed, PowerType.Minor, 3 );
			deck.Discard( deck.Flip( 5, seat: 0 ) );
			return Titles( deck.Flip( 5, seat: 0 ) ); // refilled from the 5 discards, and dealt to all piles
		}
		Run().ShouldBe( Run() );
	}

	[Fact]
	public void ADrawLargerThanThePile_RefillsFirst_AndTakesTheOldCardsFirst() {
		PowerCard[] cards = [.. typeof( RiversBounty ).ScanForMinors().Take( 12 )];
		var deck = new PowerCardDeck( cards, Seed, PowerType.Minor, 3 );
		PowerCard[] order = OneDeckOrder( cards );
		deck.Discard( deck.Flip( 2, seat: 1 ) ); // seat 1 has 2 cards left and 2 discards

		List<PowerCard> drawn = deck.Flip( 4, seat: 1 );

		drawn.Count.ShouldBe( 4 );
		Titles( drawn.Take( 2 ) ).ShouldBe( Titles( order[6..8] ) ); // its 2 remaining cards come first
	}

	[Fact]
	public void Json_RoundTrips_AndTheNextRefillShufflesTheSame() {
		PowerCard[] cards = ThirteenCards();
		var original = new PowerCardDeck( cards, Seed, PowerType.Minor, 3 );
		original.Discard( original.Flip( 5, seat: 0 ) );
		original.Flip( 1, seat: 0 ); // 1st refill
		var restored = new PowerCardDeck( cards, Seed, PowerType.Minor, 3 );
		restored.RestoreFromJson( original.ToJson() );

		// the next refill (the 2nd) uses the saved number of refills
		string AfterASecondRefill( PowerCardDeck deck ) {
			deck.Discard( deck.Flip( 4, seat: 1 ) );
			return Titles( deck.Flip( 4, seat: 1 ) );
		}

		AfterASecondRefill( restored ).ShouldBe( AfterASecondRefill( original ) );
	}

	[Fact]
	public void ASaveFromBeforeTheSplit_LoadsIntoSeat0() {
		PowerCard[] cards = ThirteenCards();
		var json = new JsonObject {
			["Cards"] = new JsonArray( cards.Take( 5 ).Select( c => c.ToJson() ).ToArray() ),
			["Discards"] = new JsonArray( cards.Skip( 5 ).Take( 2 ).Select( c => c.ToJson() ).ToArray() ),
		};
		var deck = new PowerCardDeck( cards, Seed, PowerType.Minor, 3 );

		deck.RestoreFromJson( json );

		Titles( deck.Flip( 5, seat: 0 ) ).ShouldBe( Titles( cards.Take( 5 ) ) );
		// the other seats start empty: seat 1 is refilled from the discards
		cards.Skip( 5 ).Take( 2 ).Select( c => c.Title ).ShouldContain( deck.Flip( 1, seat: 1 )[0].Title );
	}

	[Fact]
	public void Memento_RestoresPilesDiscardsAndTheRefillCount() {
		PowerCard[] cards = ThirteenCards();
		var deck = new PowerCardDeck( cards, Seed, PowerType.Minor, 3 );
		deck.Discard( deck.Flip( 5, seat: 0 ) );
		object memento = deck.Memento;

		string expected = Titles( deck.Flip( 5, seat: 0 ) ); // refills
		deck.Memento = memento;

		Titles( deck.Flip( 5, seat: 0 ) ).ShouldBe( expected );
	}

	static GameState TwoSpiritGame() => new GameConfiguration()
		.ConfigSpirits( Thunderspeaker.Name, Ocean.Name )
		.ConfigBoards( "A", "B" )
		.BuildGame();

	[Fact]
	public void AGameWithTwoSpirits_HasOnePilePerSpirit_InBothDecks() {
		var gs = TwoSpiritGame();

		gs.MajorCards!.PileCount.ShouldBe( 2 );
		gs.MinorCards!.PileCount.ShouldBe( 2 );
	}

	[Fact]
	public void ASpiritDrawsFromThePileOfItsSeat() {
		var sameGame = TwoSpiritGame(); // same configuration: the same deal
		var gs = TwoSpiritGame(); // (built last: it is the current game, which is where a spirit's seat is found)

		string bySpirit = Titles( gs.MinorCards!.Flip( gs.Spirits[1], 3 ) );

		bySpirit.ShouldBe( Titles( sameGame.MinorCards!.Flip( 3, seat: 1 ) ) );
		bySpirit.ShouldNotBe( Titles( sameGame.MinorCards!.Flip( 3, seat: 0 ) ) );
	}

	[Fact]
	public void EverySpiritsDiscards_GoToTheOneDiscardPile() {
		PowerCard[] cards = [.. typeof( RiversBounty ).ScanForMinors().Take( 12 )];
		var deck = new PowerCardDeck( cards, Seed, PowerType.Minor, 3 ); // 4, 4, 4
		List<PowerCard> seat1 = deck.Flip( 2, seat: 1 );
		List<PowerCard> seat2 = deck.Flip( 3, seat: 2 );
		deck.Discard( seat1 );
		deck.Discard( seat2 );
		deck.Flip( 4, seat: 0 ); // seat 0 is now empty

		List<PowerCard> refilled = deck.Flip( 2, seat: 0 ); // refill: the discards of both spirits are shuffled and dealt

		var discarded = seat1.Concat( seat2 ).Select( c => c.Title ).ToHashSet();
		refilled.ShouldAllBe( c => discarded.Contains( c.Title ) );
	}

	[Fact]
	public void NoSeatIsPastTheLastPile() {
		var deck = new PowerCardDeck( ThirteenCards(), Seed, PowerType.Minor, 3 );

		Should.Throw<ArgumentOutOfRangeException>( () => deck.Flip( 1, seat: 3 ) );
		Should.Throw<ArgumentOutOfRangeException>( () => deck.Flip( 1, seat: -1 ) );
	}
}
