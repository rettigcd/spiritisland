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
/// reshuffled, finishes each copy with random play, and picks the option with the best mean <see cref="Payoff"/>.
/// </summary>
public sealed class FlatMonteCarloPolicy( int seed, int rolloutsPerOption ) : IPolicy {

	public int RolloutsPerOption { get; } = rolloutsPerOption;

	/// <summary> Called after each decision with what the rollouts found (for the "too simple" metric). </summary>
	public Action<DecisionStats>? OnDecision { get; init; }

	readonly Random _rnd = new( seed );

	public string Choose( AgentGame game, DecisionSnapshot decision ) {
		JsonObject save = game.Save();
		var means = new double[decision.Options.Length];
		for( int o = 0; o < decision.Options.Length; ++o ) {
			double total = 0;
			for( int i = 0; i < RolloutsPerOption; ++i )
				total += Rollout( save, decision.Options[o], _rnd.Next() );
			means[o] = total / RolloutsPerOption;
		}
		int best = 0;
		for( int o = 1; o < means.Length; ++o )
			if( means[o] > means[best] ) best = o;
		OnDecision?.Invoke( new DecisionStats( decision.Prompt, decision.Options, means, best ) );
		return decision.Options[best];
	}

	/// <summary> One playout: restore the game, reshuffle what's unseen, take the option, play randomly to the end. </summary>
	public static double Rollout( JsonObject save, string option, int seed )
		=> Task.Run( () => { // its own execution context: ActionScope is ambient, and the real game's must not change
			AgentGame copy = AgentGame.Restore( save );
			var rnd = new Random( seed );
			Determinize.Reshuffle( copy.GameState, rnd );
			DecisionSnapshot d = copy.GetDecision()!;
			copy.Select( d.Version, option );
			for( int n = 0; n < GameRunner.MaxDecisions && copy.GetDecision() is { } next; ++n )
				copy.Select( next.Version, next.Options[rnd.Next( next.Options.Length )] );
			return Payoff.Of( copy.GameState );
		} ).GetAwaiter().GetResult();
}

/// <summary> One decision as a search saw it: the mean payoff of each option, and which was chosen. </summary>
public record DecisionStats( string Prompt, string[] Options, double[] Means, int Chosen );
