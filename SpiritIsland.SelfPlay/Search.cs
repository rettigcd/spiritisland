using System.Text.Json.Nodes;
using SpiritIsland.Agent;

namespace SpiritIsland.SelfPlay;

/// <summary>
/// What a search maximizes (docs/self-play/plan.md, "the search does not use the official score as its payoff for a loss").
/// Ordered by weights wide enough that each term only breaks ties in the one before: a win beats any loss (wins ranked by
/// the official score); then invader cards drawn (time survived); then fear cards earned; then living Dahan minus Blight.
/// </summary>
public static class Payoff {

	public static double Of( GameState gs ) {
		ActionScope.Initialize( gs.RootScope );
		GameScore score = GameScore.Of( gs );
		if( score.Victory ) return 1_000_000 + score.Total;
		Fear fear = gs.Fear;
		int fearCards = fear.ResolvedCardCount + fear.ActivatedCards.Count;
		return 10_000 * score.InvaderCardsOut + 100 * fearCards + Math.Clamp( score.Dahan - score.Blight, -99, 99 );
	}

	/// <summary> The same payoff for a finished game's record (for comparing policies on the runner's own output). </summary>
	public static double Of( GameRecord r )
		=> r.Won ? 1_000_000 + r.Score : 10_000 * r.InvaderCardsOut + 100 * r.FearCardsEarned + Math.Clamp( r.Dahan - r.Blight, -99, 99 );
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
	public string RolloutPolicy { get; } = rolloutPolicy is "random" or "rules" ? rolloutPolicy
		: throw new ArgumentException( $"Rollouts are played by 'random' or 'rules', not '{rolloutPolicy}'." );

	/// <summary> Called after each decision with what the rollouts found. </summary>
	public Action<DecisionStats>? OnDecision { get; init; }

	readonly Random _rnd = new( seed );

	public string Choose( AgentGame game, DecisionSnapshot decision ) {
		JsonObject save = game.Save();
		int n = decision.Options.Length;
		var means = new double[n];
		var sds = new double[n];
		var results = new double[RolloutsPerOption];
		for( int o = 0; o < n; ++o ) {
			for( int i = 0; i < RolloutsPerOption; ++i )
				results[i] = Rollout( save, decision.Options[o], _rnd.Next(), RolloutPolicy );
			means[o] = results.Average();
			sds[o] = RolloutsPerOption < 2 ? 0 : Math.Sqrt( results.Sum( x => (x - means[o]) * (x - means[o]) ) / (RolloutsPerOption - 1) );
		}
		int best = 0, worst = 0;
		for( int o = 1; o < n; ++o ) {
			if( means[o] > means[best] ) best = o;
			if( means[o] < means[worst] ) worst = o;
		}
		var stats = new DecisionStats( decision.Prompt, decision.Options, means, sds, best );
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
		double se = Math.Sqrt( (s.Sds[s.Chosen] * s.Sds[s.Chosen] + s.Sds[worst] * s.Sds[worst]) / RolloutsPerOption );
		if( diff > 2 * se && diff > 0 ) ++_mattered;
		_spreadSum += diff / 10_000;
	}

	int _searched, _mattered;
	double _spreadSum;

	public SearchSummary Summary => new( _searched, _mattered, _searched == 0 ? 0 : _spreadSum / _searched );

	/// <summary> One playout: restore the game, reshuffle what's unseen, take the option, play to the end. </summary>
	public static double Rollout( JsonObject save, string option, int seed, string rolloutPolicy = "random" )
		=> Task.Run( () => { // its own execution context: ActionScope is ambient, and the real game's must not change
			AgentGame copy = AgentGame.Restore( save );
			var rnd = new Random( seed );
			Determinize.Reshuffle( copy.GameState, rnd );
			DecisionSnapshot d = copy.GetDecision()!;
			copy.Select( d.Version, option );
			IPolicy policy = Policies.Create( rolloutPolicy, rnd.Next() );
			for( int k = 0; k < GameRunner.MaxDecisions && copy.GetDecision() is { } next; ++k )
				copy.Select( next.Version, policy.Choose( copy, next ) );
			return Payoff.Of( copy.GameState );
		} ).GetAwaiter().GetResult();
}

/// <summary> One decision as a search saw it: each option's mean payoff and its standard deviation, and which was chosen. </summary>
public record DecisionStats( string Prompt, string[] Options, double[] Means, double[] Sds, int Chosen );

/// <summary> A policy that searches can say, after a game, how much its decisions mattered. </summary>
public interface IReportsSearch { SearchSummary Summary { get; } }

/// <param name="Searched">Decisions with a real choice (two or more options) that the search evaluated.</param>
/// <param name="Mattered">Of those, how many had a best option clearly (beyond rollout noise) better than the worst.</param>
/// <param name="MeanSpread">Best minus worst option, in rounds survived, averaged over the searched decisions.</param>
public record SearchSummary( int Searched, int Mattered, double MeanSpread );
