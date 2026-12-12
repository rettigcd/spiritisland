namespace SpiritIsland;

/// <summary>
/// A Major or Minor power card deck, split into one pile per spirit (seat). The deck is shuffled once and cut into consecutive
/// piles: with 3 spirits, seat 0 gets the first third, seat 1 the next third and seat 2 the last. Each spirit draws only from its
/// own pile, so what one spirit draws does not depend on what another drew. There is one discard pile for the whole deck: every
/// spirit's discards go to it. When a pile has fewer cards than a draw needs, the discard pile is shuffled (from the deck's seed
/// and the number of refills so far) and dealt onto the bottoms of all the piles, always onto the smallest pile, so the piles
/// stay balanced. There is always a pile for each seat. With one pile (a solo game) this is the whole deck, as before.
/// </summary>
public sealed class PowerCardDeck : IHaveMemento {

	#region constructor

	/// <param name="pileCount"> The number of spirits (seats) that share this deck: one pile for each. </param>
	public PowerCardDeck(IList<PowerCard> cards, int seed, PowerType powerType, int pileCount = 1) {
		if(pileCount < 1) throw new ArgumentOutOfRangeException(nameof(pileCount), "a deck needs at least 1 pile");
		PowerType = powerType;
		_seed = seed;

		var temp = cards.ToArray();
		new Random(seed).Shuffle(temp);

		// Top of the deck first. (The deck used to be a Stack built from the shuffled array, so its top was the last card.)
		Array.Reverse(temp);

		// Cut into consecutive piles; when the cards do not divide evenly, the first seats get the extra cards.
		int each = temp.Length / pileCount;
		int extra = temp.Length % pileCount;
		_piles = new List<PowerCard>[pileCount];
		int next = 0;
		for(int i = 0; i < pileCount; ++i) {
			int size = each + (i < extra ? 1 : 0);
			_piles[i] = [.. temp[next..(next + size)]];
			next += size;
		}
	}

	#endregion constructor

	public PowerType PowerType { get; }

	/// <summary> The number of piles (spirits) the deck is split between. </summary>
	public int PileCount => _piles.Length;

	/// <summary> Flips cards off the top of the seat's pile. </summary>
	public List<PowerCard> Flip( int count, int seat = 0 ) {
		int pile = PileOf( seat );
		if(_piles[pile].Count < count)
			Refill();
		var flipped = new List<PowerCard>();
		for(int i = 0; i < count; ++i)
			flipped.Add( Pop( pile ) );
		return flipped;
	}

	public PowerCard FlipNext( int seat = 0 ) => Flip( 1, seat )[0];

	/// <summary> Returns cards to the discard pile, which is the same for every spirit. </summary>
	public void Discard( IEnumerable<PowerCard> discards ) => _discards.AddRange( discards );

	/// <summary> Flips cards off the top of the spirit's pile, in an action: the cards are seen, which is logged (<see cref="Log.PowerCardsFlipped"/>). </summary>
	public List<PowerCard> Flip( Spirit spirit, int count ) {
		List<PowerCard> flipped = Flip( count, SeatOf( spirit ) );
		ActionScope.Current.Log( new Log.PowerCardsFlipped( flipped.Count ) );
		return flipped;
	}

	public PowerCard FlipNext( Spirit spirit ) => Flip( spirit, 1 )[0];

	/// <summary>
	/// For search (determinization): reshuffles the unseen cards across the piles, keeping each pile's size, so a lookahead
	/// cannot exploit the real order. Never call this in a real game.
	/// </summary>
	public void ShuffleUnseen( Random rnd ) {
		PowerCard[] all = [.. _piles.SelectMany( p => p )];
		rnd.Shuffle( all );
		int next = 0;
		foreach(List<PowerCard> pile in _piles) {
			int size = pile.Count;
			pile.Clear();
			pile.AddRange( all[next..(next + size)] );
			next += size;
		}
	}

	/// <summary> A spirit's seat is its index in the game's spirits. </summary>
	static int SeatOf( Spirit spirit ) {
		int seat = Array.IndexOf( GameState.Current.Spirits, spirit );
		return 0 <= seat ? seat : throw new InvalidOperationException( $"{spirit.SpiritName} is not one of the game's spirits." );
	}

	#region Save/Restore

	public object Memento {
		get => new MyMemento( this );
		set => ((MyMemento)value).Restore( this );
	}

	class MyMemento( PowerCardDeck _src ) {
		public void Restore( PowerCardDeck src ) {
			for(int i = 0; i < piles.Length; ++i)
				src._piles[i].SetItems( piles[i] );
			src._discards.SetItems( discards );
			src._refillCount = refillCount;
		}
		readonly PowerCard[][] piles = [.. _src._piles.Select( p => p.ToArray() )];
		readonly PowerCard[] discards = [.. _src._discards];
		readonly int refillCount = _src._refillCount;
	}

	#endregion

	#region Json

	/// <summary>
	/// "Piles" holds one array of cards per seat and "Discards" the one discard pile; index [0] of a pile is its top. Each entry is just
	/// `PowerCard.ToJson()` - its bare `Title`, resolved back via the single shared `PowerCardRegistry`. "Refills" is how many
	/// times a pile has been refilled, which with the deck's seed decides the next shuffle, so a loaded game shuffles the way
	/// the original run would have.
	/// </summary>
	public JsonObject ToJson() => new JsonObject {
		["Piles"] = new JsonArray( _piles.Select( p => (JsonNode)CardsToJson( p ) ).ToArray() ),
		["Discards"] = CardsToJson( _discards ),
		["Refills"] = _refillCount,
	};

	static JsonArray CardsToJson( IEnumerable<PowerCard> cards ) => new JsonArray( cards.Select( c => c.ToJson() ).ToArray() );

	static PowerCard[] CardsFromJson( JsonNode json ) => [.. ( (JsonArray)json ).Select( n => PowerCardRegistry.Deserialize( n! ) )];

	/// <summary> Restores onto this existing deck (built through the normal constructor, so PowerType, the seed and the number of
	/// piles are already set) rather than constructing a new one - same "restore onto existing" shape as
	/// Fear.RestoreFromJson/InvaderDeck.RestoreFromJson. </summary>
	/// <remarks> A save made before the deck was split has one "Cards" array and the same "Discards" array: the cards become seat 0's pile. </remarks>
	public void RestoreFromJson( JsonObject json ) {
		_discards.SetItems( CardsFromJson( json["Discards"]! ) );
		if(json.ContainsKey( "Piles" )) {
			var piles = (JsonArray)json["Piles"]!;
			if(piles.Count != _piles.Length)
				throw new InvalidOperationException( $"The saved deck has {piles.Count} piles but this deck has {_piles.Length}." );
			for(int i = 0; i < _piles.Length; ++i)
				_piles[i].SetItems( CardsFromJson( piles[i]! ) );
			_refillCount = json["Refills"]!.GetValue<int>();
		} else {
			for(int i = 0; i < _piles.Length; ++i)
				_piles[i].SetItems( i == 0 ? CardsFromJson( json["Cards"]! ) : [] );
			_refillCount = 0;
		}
	}

	#endregion Json

	#region private

	int PileOf( int seat )
		=> 0 <= seat && seat < _piles.Length ? seat : throw new ArgumentOutOfRangeException( nameof( seat ), $"seat {seat}: the deck has {_piles.Length} piles" );

	PowerCard Pop( int pile ) {
		List<PowerCard> cards = _piles[pile];
		if(cards.Count == 0)
			throw new InvalidOperationException( $"The {PowerType} deck has no more cards for seat {pile}." );
		PowerCard next = cards[0];
		cards.RemoveAt( 0 );
		return next;
	}

	/// <summary>
	/// Shuffles the discard pile and deals it onto the bottoms of the piles, each card onto the smallest pile (the lowest seat
	/// when they are the same size), so that the piles end up as even as they can be. With every spirit's discards in the one
	/// pile, a pile is never still short afterwards.
	/// </summary>
	void Refill() {
		PowerCard[] shuffled = [.. _discards];
		_discards.Clear();
		new Random( unchecked( _seed * 486187739 + _refillCount ) ).Shuffle( shuffled );
		++_refillCount;

		foreach(PowerCard card in shuffled) {
			int smallest = 0;
			for(int i = 1; i < _piles.Length; ++i)
				if(_piles[i].Count < _piles[smallest].Count)
					smallest = i;
			_piles[smallest].Add( card );
		}
	}

	readonly int _seed;
	int _refillCount = 0;
	readonly List<PowerCard>[] _piles;
	readonly List<PowerCard> _discards = [];

	#endregion
}
