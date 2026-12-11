using System.Text.Json.Nodes;
using SpiritIsland.Agent;

namespace SpiritIsland.SelfPlay;

/// <summary>
/// "look:&lt;n&gt;[:&lt;inner&gt;]" (River focus, 2026-12-11): a short lookahead with a hand-written evaluation, instead of
/// rollouts to the end of the game (which almost never win, so they can't tell a good move from a lucky one). For each
/// decision with a real choice, each option gets <paramref name="rolloutsPerOption"/> continuations played by the inner
/// policy (rules3 by default) until the next Invader phase is over; the board is then scored by <see cref="Evaluate"/> and
/// the option with the best mean is taken. Unseen cards are reshuffled for each continuation.
/// Every decision is searched, the engine's too: leaving growth, tracks and card draws to the inner policy did worse (River,
/// seeds 1-100: 1 win and 6.4 rounds against 4 and 7.0), and so did never forgetting a unique card (better in 16 games,
/// worse in 49: River does well trading a unique card for a Major).
/// <paramref name="phases"/>: how many Invader phases to look past (1: the next one).
/// </summary>
public sealed class LookaheadPolicy( int seed, int rolloutsPerOption, string inner = "rules3", int phases = 1 ) : IPolicy {

	readonly Random _rnd = new( seed );
	public string Inner { get; } = inner;

	public string Choose( AgentGame game, DecisionSnapshot decision ) {
		string[] options = decision.Options;
		if( options.Length < 2 ) return options[0];
		JsonObject save = game.Save();
		var (round, phase) = (game.GameState.RoundNumber, game.GameState.Phase);
		// The Invader phase to look past: this round's, or next round's if this round's is over.
		int target = (phase is Phase.Slow ? round + 1 : round) + phases - 1;
		string best = options[0];
		double bestMean = double.NegativeInfinity;
		foreach( string option in options ) {
			double mean = Enumerable.Range( 0, rolloutsPerOption )
				.Average( _ => Rollout( (JsonObject)save.DeepClone(), option, _rnd.Next(), target ) );
			if( mean > bestMean ) { bestMean = mean; best = option; }
		}
		return best;
	}

	double Rollout( JsonObject save, string option, int rolloutSeed, int targetRound )
		=> Task.Run( () => { // its own execution context: ActionScope is ambient, and the real game's must not change
			AgentGame copy = AgentGame.Restore( save );
			var rnd = new Random( rolloutSeed );
			Determinize.Reshuffle( copy.GameState, rnd );
			copy.Select( copy.GetDecision()!.Version, option );
			IPolicy policy = Policies.Create( Inner, rnd.Next() );
			for( int k = 0; k < GameRunner.MaxDecisions && copy.GetDecision() is { } next; ++k ) {
				GameState g = copy.GameState;
				if( g.RoundNumber > targetRound || g.RoundNumber == targetRound && g.Phase == Phase.Slow ) break;
				copy.Select( next.Version, policy.Choose( copy, next ) );
			}
			ActionScope.Initialize( copy.GameState.RootScope );
			return Evaluate( copy.GameState );
		} ).GetAwaiter().GetResult();

	/// <summary>
	/// How good the board looks just after an Invader phase, in rough "blight" units (higher is better). Hand-written;
	/// the weights are first guesses, to be tuned on the spirit in focus:
	/// - the game's result, if it ended (win +1000, loss -1000);
	/// - Blight on the island (-10 each), and -40 once the Blight card has flipped (the next run-out loses);
	/// - Invaders: Explorer 1, Town 2.5, City 4 (each is future damage and stands between the spirits and a fear victory);
	///   in lands the next Ravage hits, -8 more if their attack (after Defend) will blight the land; in lands the next Build
	///   hits, -2 (a Town or City is coming);
	/// - Dahan +1 each; fear cards earned +6 each, fear in the pool +0.5 each;
	/// - presence on the island +2 each, destroyed presence -4 each; the engine: +1 per energy and +2 per card play a turn.
	/// </summary>
	public static double Evaluate( GameState gs ) {
		if( gs.Result is { } over ) return over.Result == GameOverResult.Victory ? 1000 : -1000;
		Spirit spirit = gs.Spirits.Single();
		double v = 0;
		foreach( Space s in gs.Spaces_Existing ) {
			int blight = s.Blight.Count;
			v -= 10 * blight;
			int attack = 0;
			double invaders = 0;
			foreach( HumanToken t in s.InvaderTokens() ) {
				int n = s[t];
				attack += n * t.Attack;
				invaders += n * (t.Class == Human.City ? 4 : t.Class == Human.Town ? 2.5 : 1);
			}
			v -= invaders;
			if( invaders > 0 && Matches( gs.InvaderDeck.Ravage, s ) && attack - s.Defend.Count >= 2 ) v -= 8;
			if( invaders > 0 && Matches( gs.InvaderDeck.Build, s ) ) v -= 2;
			v += s.Sum( Human.Dahan );
			v += 2 * spirit.Presence.CountOn( s );
		}
		if( gs.BlightCard.CardFlipped ) v -= 40;
		Fear fear = gs.Fear;
		v += 6 * (fear.ResolvedCardCount + fear.ActivatedCards.Count) + 0.5 * fear.EarnedFear;
		v -= 4 * spirit.Presence.Destroyed.Count;
		v += spirit.Presence.EnergyPerTurn + 2 * spirit.Presence.CardPlayPerTurn;
		return v;
	}

	static bool Matches( InvaderSlot slot, Space s ) => slot.Cards.Any( card => card.MatchesCard( s ) );
}
