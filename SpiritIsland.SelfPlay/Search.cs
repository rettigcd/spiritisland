using System.Text.Json.Nodes;
using SpiritIsland.Agent;

namespace SpiritIsland.SelfPlay;

/// <summary>
/// What a search maximizes (docs/self-play/plan.md, "the search does not use the official score as its payoff for a loss").
/// Ordered by weights wide enough that each term only breaks ties in the one before: a win beats any loss (wins ranked by
/// the official score); then invader cards drawn (time survived); then fear cards earned; then living Dahan minus Blight.
/// </summary>
public static class Payoff {

	/// <summary>
	/// "survival" (default): as above. "progress": a fear card earned counts as much as an invader card drawn, so progress
	/// toward a fear victory competes with time survived instead of only breaking ties. Set by --payoff; passed to worker
	/// processes through the environment, which they inherit.
	/// </summary>
	public static bool Progress { get; set; } = Environment.GetEnvironmentVariable( EnvVar ) == "progress";

	/// <summary> "powers": not the game's outcome but the spirit's engine, <see cref="PowerMeter"/>'s score over its first rounds
	/// (x 10,000, so reports in "cards" read as power points). Rollouts stop when those rounds are over. </summary>
	public static bool Powers { get; set; } = Environment.GetEnvironmentVariable( EnvVar ) == "powers";
	public const string EnvVar = "SELFPLAY_PAYOFF";

	static int FearWeight => Progress ? 10_000 : 100;

	public static double Of( GameState gs ) {
		ActionScope.Initialize( gs.RootScope );
		GameScore score = GameScore.Of( gs );
		if( score.Victory ) return 1_000_000 + score.Total;
		Fear fear = gs.Fear;
		int fearCards = fear.ResolvedCardCount + fear.ActivatedCards.Count;
		return 10_000 * score.InvaderCardsOut + FearWeight * fearCards + Math.Clamp( score.Dahan - score.Blight, -99, 99 );
	}

	/// <summary> The same payoff for a finished game's record (for comparing policies on the runner's own output). </summary>
	public static double Of( GameRecord r )
		=> r.Won ? 1_000_000 + r.Score : 10_000 * r.InvaderCardsOut + FearWeight * r.FearCardsEarned + Math.Clamp( r.Dahan - r.Blight, -99, 99 );
}

/// <summary> Hides from a lookahead what the spirit hasn't seen, by reshuffling it (determinization). </summary>
public static class Determinize {

	/// <summary> Reshuffles the unrevealed invader cards (within stage), both power decks and the unearned fear cards. </summary>
	public static void Reshuffle( GameState gs, Random rnd ) {
		gs.InvaderDeck.ShuffleUnrevealed( rnd );
		gs.MinorCards?.ShuffleUnseen( rnd );
		gs.MajorCards?.ShuffleUnseen( rnd );
		gs.Fear.ShuffleUnearned( rnd );
	}
}

/// <summary>
/// Flat Monte Carlo: tries each option in <see cref="RolloutsPerOption"/> copies of the game, each with the unseen cards
/// reshuffled, finishes each copy with the rollout policy (random or rules), and picks the option with the best mean
/// <see cref="Payoff"/>. Also measures how much each decision mattered (<see cref="Summary"/>, the "too simple" metric).
/// </summary>
public sealed class FlatMonteCarloPolicy( int seed, int rolloutsPerOption, string rolloutPolicy = "random" ) : IPolicy, IReportsSearch {

	public int RolloutsPerOption { get; } = rolloutsPerOption;
	public string RolloutPolicy { get; } = rolloutPolicy.Split( '+' )[0] is "random" or "rules" or "rules2" or "rules3" ? rolloutPolicy
		: throw new ArgumentException( $"Rollouts are played by 'random', 'rules' or 'rules2' (with extras), not '{rolloutPolicy}'." );

	/// <summary> Called after each decision with what the rollouts found. </summary>
	public Action<DecisionStats>? OnDecision { get; init; }

	readonly Random _rnd = new( seed );

	/// <summary>
	/// When true, the same budget (rollouts per option x options) is spent by successive halving: each round splits its share
	/// evenly over the options still in, then drops the worse half, so close options get most of the rollouts.
	/// </summary>
	public bool Halving { get; init; }

	public string Choose( AgentGame game, DecisionSnapshot decision ) {
		JsonObject save = game.Save();
		int n = decision.Options.Length;
		var samples = new List<double>[n];
		for( int o = 0; o < n; ++o ) samples[o] = [];
		void Sample( int o, int count ) {
			for( int i = 0; i < count; ++i )
				samples[o].Add( Rollout( save, decision.Options[o], _rnd.Next(), RolloutPolicy ) );
		}

		if( !Halving )
			for( int o = 0; o < n; ++o ) Sample( o, RolloutsPerOption );
		else {
			int budget = RolloutsPerOption * n;
			int rounds = Math.Max( 1, (int)Math.Ceiling( Math.Log2( n ) ) );
			List<int> alive = [.. Enumerable.Range( 0, n )];
			for( int r = 0; r < rounds && alive.Count > 1; ++r ) {
				int each = Math.Max( 1, budget / (rounds * alive.Count) );
				foreach( int o in alive ) Sample( o, each );
				alive = [.. alive.OrderByDescending( o => samples[o].Average() ).Take( (alive.Count + 1) / 2 )];
			}
		}

		var means = samples.Select( l => l.Average() ).ToArray();
		var sds = samples.Select( ( l, o ) => l.Count < 2 ? 0 : Math.Sqrt( l.Sum( x => (x - means[o]) * (x - means[o]) ) / (l.Count - 1) ) ).ToArray();
		var counts = samples.Select( l => l.Count ).ToArray();
		// Best: the highest mean among the options sampled most (halving's survivors; all of them for plain flat search).
		int most = counts.Max();
		int best = Enumerable.Range( 0, n ).Where( o => counts[o] == most ).MaxBy( o => means[o] );
		int worst = Enumerable.Range( 0, n ).MinBy( o => means[o] );
		var stats = new DecisionStats( decision.Prompt, decision.Options, means, sds, best, counts );
		Record( stats, worst );
		OnDecision?.Invoke( stats );
		return decision.Options[best];
	}

	/// <summary>
	/// A decision "mattered" when its best option beats its worst by more than twice the standard error of that difference
	/// (so rollout noise alone rarely counts). The spread is in rounds survived: <see cref="Payoff"/> gives 10,000 a card drawn.
	/// </summary>
	void Record( DecisionStats s, int worst ) {
		++_searched;
		double diff = s.Means[s.Chosen] - s.Means[worst];
		double se = Math.Sqrt( s.Sds[s.Chosen] * s.Sds[s.Chosen] / s.Counts[s.Chosen] + s.Sds[worst] * s.Sds[worst] / s.Counts[worst] );
		if( diff > 2 * se && diff > 0 ) ++_mattered;
		_spreadSum += diff / 10_000;
	}

	int _searched, _mattered;
	double _spreadSum;

	public SearchSummary Summary => new( _searched, _mattered, _searched == 0 ? 0 : _spreadSum / _searched );

	/// <summary> One playout: restore the game, reshuffle what's unseen, take the option (if any), play to the end. </summary>
	/// <param name="meter"> With <see cref="Payoff.Powers"/>: what the line scored before this point (copied, not changed). </param>
	/// <param name="powers"> Score the power score, not the game's outcome (default: <see cref="Payoff.Powers"/>). </param>
	public static double Rollout( JsonObject save, string? option, int seed, string rolloutPolicy = "random", PowerMeter? meter = null, bool? powers = null )
		=> Task.Run( () => { // its own execution context: ActionScope is ambient, and the real game's must not change
			AgentGame copy = AgentGame.Restore( save );
			var rnd = new Random( seed );
			Determinize.Reshuffle( copy.GameState, rnd );
			PowerMeter? m = powers ?? Payoff.Powers ? meter?.Clone() ?? new PowerMeter() : null;
			m?.Observe( copy.GameState );
			if( option is not null ) copy.Select( copy.GetDecision()!.Version, option );
			IPolicy policy = Policies.Create( rolloutPolicy, rnd.Next() );
			for( int k = 0; k < GameRunner.MaxDecisions && copy.GetDecision() is { } next; ++k ) {
				if( m is not null ) {
					if( copy.GameState.RoundNumber > PowerMeter.Rounds ) break;
					m.Observe( copy.GameState );
				}
				copy.Select( next.Version, policy.Choose( copy, next ) );
			}
			return m is not null ? 10_000 * m.Score : Payoff.Of( copy.GameState );
		} ).GetAwaiter().GetResult();
}

/// <summary> One decision as a search saw it: each option's mean payoff, its standard deviation and rollout count, and which was chosen. </summary>
public record DecisionStats( string Prompt, string[] Options, double[] Means, double[] Sds, int Chosen, int[] Counts );

/// <summary> A policy that searches can say, after a game, how much its decisions mattered. </summary>
public interface IReportsSearch { SearchSummary Summary { get; } }

/// <param name="Searched">Decisions with a real choice (two or more options) that the search evaluated.</param>
/// <param name="Mattered">Of those, how many had a best option clearly (beyond rollout noise) better than the worst.</param>
/// <param name="MeanSpread">Best minus worst option, in rounds survived, averaged over the searched decisions.</param>
public record SearchSummary( int Searched, int Mattered, double MeanSpread );
