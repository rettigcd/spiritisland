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

	public PowerMeter Clone() {
		var copy = new PowerMeter();
		_cards.CopyTo( copy._cards, 0 );
		_tiers.CopyTo( copy._tiers, 0 );
		return copy;
	}

	public void Observe( GameState gs ) {
		int round = gs.RoundNumber;
		if( round < 1 || Rounds < round ) return;
		Spirit spirit = gs.Spirits.Single();
		_cards[round] = Math.Max( _cards[round], spirit.InPlay.Sum( c => CardPoints( c.Cost ) ) );
		_tiers[round] = Math.Max( _tiers[round], TiersMet( spirit ) );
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
}
