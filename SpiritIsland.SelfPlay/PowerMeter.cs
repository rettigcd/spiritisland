namespace SpiritIsland.SelfPlay;

/// <summary>
/// How well a spirit runs its engine early on: Powers played and innate tiers met in the first rounds, weighted.
/// - A card played counts 1 + cost/2 (0 energy: 1, 1: 1.5, 2: 2, 4: 3): bigger Powers count for more.
/// - Each innate tier whose elements are met counts 1 (met, not necessarily used: range or targets aren't checked).
/// - Earlier rounds count more (initiative): round 1 x1.75, 2 x1.5, 3 x1.25, 4 x1.
/// Read by watching the game at every decision: for each round, the most card points in play and the most tiers met
/// (cards in play are cleared when time passes, so the round's maximum is what was played that round).
/// </summary>
public sealed class PowerMeter {

	public const int Rounds = 4;

	public static double CardPoints( int cost ) => 1 + cost / 2.0;
	public static double RoundWeight( int round ) => 1 + 0.25 * (Rounds - round);

	readonly double[] _cards = new double[Rounds + 1];
	readonly int[] _tiers = new int[Rounds + 1];
	// The energy budget, per round (not scored): income from the track, energy spent on cards, energy left at the
	// round's last decision; cards played and card plays allowed.
	readonly int[] _income = new int[Rounds + 1], _spent = new int[Rounds + 1], _left = new int[Rounds + 1];
	readonly int[] _played = new int[Rounds + 1], _plays = new int[Rounds + 1];

	public PowerMeter Clone() {
		var copy = new PowerMeter();
		_cards.CopyTo( copy._cards, 0 );
		_tiers.CopyTo( copy._tiers, 0 );
		_income.CopyTo( copy._income, 0 );
		_spent.CopyTo( copy._spent, 0 );
		_left.CopyTo( copy._left, 0 );
		_played.CopyTo( copy._played, 0 );
		_plays.CopyTo( copy._plays, 0 );
		return copy;
	}

	public void Observe( GameState gs ) {
		int round = gs.RoundNumber;
		if( round < 1 || Rounds < round ) return;
		Spirit spirit = gs.Spirits.Single();
		_cards[round] = Math.Max( _cards[round], spirit.InPlay.Sum( c => CardPoints( c.Cost ) ) );
		_tiers[round] = Math.Max( _tiers[round], TiersMet( spirit ) );
		_income[round] = Math.Max( _income[round], spirit.Presence.EnergyPerTurn );
		_spent[round] = Math.Max( _spent[round], spirit.InPlay.Sum( c => c.Cost ) );
		_left[round] = spirit.Energy;
		_played[round] = Math.Max( _played[round], spirit.InPlay.Count );
		_plays[round] = Math.Max( _plays[round], spirit.NumberOfCardsPlayablePerTurn );
	}

	public static int TiersMet( Spirit spirit ) {
		CountDictionary<Element> have = spirit.Elements.Elements;
		return spirit.InnatePowers.SelectMany( i => i.DrawableOptions )
			.Count( tier => tier.Elements.All( need => need.Value <= have[need.Key] ) );
	}

	public double Cards => Enumerable.Range( 1, Rounds ).Sum( r => RoundWeight( r ) * _cards[r] );
	public double Tiers => Enumerable.Range( 1, Rounds ).Sum( r => RoundWeight( r ) * _tiers[r] );
	public double Score => Cards + Tiers;

	/// <summary> Per round, unweighted: "cardPoints/tiers" joined by ' '. </summary>
	public string ByRound => string.Join( " ", Enumerable.Range( 1, Rounds ).Select( r => $"{_cards[r]:0.#}/{_tiers[r]}" ) );

	/// <summary> Per round: "income/spent/left played/allowed" joined by ' | '. </summary>
	public string EnergyByRound => string.Join( " | ", Enumerable.Range( 1, Rounds ).Select( r => $"{_income[r]}/{_spent[r]}/{_left[r]} {_played[r]}/{_plays[r]}" ) );
}
