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
public sealed class LookaheadPolicy( int seed, int rolloutsPerOption, string inner = "rules3", int phases = 1 ) : IPolicy, IReportsSearch {

	readonly Random _rnd = new( seed );
	public string Inner { get; } = inner;

	/// <summary>
	/// Every option gets the same continuation seeds (SELFPLAY_SHARED_SEEDS=1). Off by default: at look:8 on River (seeds
	/// 1-100) shared seeds did worse (2 wins, 7.7 rounds against 5 and 8.1), likely because every choice then fits the same
	/// few imagined futures.
	/// </summary>
	public static bool SharedSeeds { get; set; } = Environment.GetEnvironmentVariable( "SELFPLAY_SHARED_SEEDS" ) == "1";

	/// <summary> Play cards while any is affordable (never "Done" in "Play power card"); SELFPLAY_PLAYALL=0 turns it off. </summary>
	public static bool PlayAll { get; set; } = Environment.GetEnvironmentVariable( "SELFPLAY_PLAYALL" ) != "0";

	/// <summary>
	/// Prompts the inner policy decides in the real game, without search: SELFPLAY_RULE_PROMPTS (a regex; "-" for none)
	/// if set, else the spirit's own entry in <see cref="SpiritRulePrompts"/>.
	/// </summary>
	static System.Text.RegularExpressions.Regex? RulePromptsFor( string spirit )
		=> Environment.GetEnvironmentVariable( "SELFPLAY_RULE_PROMPTS" ) is { Length: > 0 } r ? (r == "-" ? null : new( r ))
			: SpiritRulePrompts.TryGetValue( spirit, out string? own ) ? new( own ) : null;

	/// <summary>
	/// Per spirit, prompts left to the rules. Vital Strength: growth, by the "cycle" rule (the author's two-round cycle: a new
	/// land, then G2 there), with the search still placing the presence: 14 of 50 (seeds 1-50) and 18 of 100 (51-150)
	/// against 8 and 10 with growth searched (2026-12-12).
	/// Dances Up Earthquakes: card plays and Impending by the "impend" rule (keep a play for a card costing 2+, impend the
	/// costliest, pay all the energy it can onto it): look:32, seeds 101-130, 13 of 30 against 3 (and 5 with the rule but
	/// these prompts searched) (2026-12-12).
	/// </summary>
	public static readonly IReadOnlyDictionary<string, string> SpiritRulePrompts = new Dictionary<string, string> {
		["Vital Strength of the Earth"] = "^Select Growth",
		["Dances Up Earthquakes"] = "^(Make Impending|Add pending energy|Play power card)",
	};

	System.Text.RegularExpressions.Regex? _rulePrompts;
	bool _rulePromptsRead;
	IPolicy? _innerPolicy;

	public string Choose( AgentGame game, DecisionSnapshot decision ) {
		string[] options = RulesPolicy.WithoutBoardPlacement( decision.Prompt,
			RulesPolicy.WithoutCostlyRise( game.GameState, decision.Options ) ); // (before "Done" goes: declining may be the point)
		// A played card is always resolved: skipping it only looked better when the inner policy aimed it badly.
		if( decision.Prompt.StartsWith( "Select " ) && decision.Prompt.EndsWith( " to resolve" ) && options.Length > 1 )
			options = [.. options.Where( o => o != "Done" )];
		// (Not for Dances with "impend": a play kept back becomes an Impending card.)
		if( PlayAll && decision.Prompt.StartsWith( "Play power card" ) && options.Length > 1
			&& !SpiritProfiles.For( game.GameState.Spirits.Single().SpiritName ).Contains( "impend" ) )
			options = [.. options.Where( o => o != "Done" )];
		// Damage to Invaders that is on offer is always dealt (seed 4, Sun Bright: Tempest stopped with a point left).
		if( (decision.Prompt.StartsWith( "Damage" ) || decision.Prompt.StartsWith( "Do 1 point of damage" )) && options.Length > 1 )
			options = [.. options.Where( o => o != "Done" )];
		if( options.Length < 2 ) return options[0];
		// "bank": saving up for a costly card is past the search's horizon, so the rule decides when it applies.
		if( decision.Prompt.StartsWith( "Select Growth" ) && SpiritProfiles.For( game.GameState.Spirits.Single().SpiritName ).Contains( "bank" )
			&& RulesPolicy.Bank( game.GameState, options ) is { } bank ) return bank;
		// Prompts left to the inner policy, not searched (see RulePromptsFor): a plan the rules follow.
		if( !_rulePromptsRead ) { _rulePrompts = RulePromptsFor( game.GameState.Spirits.Single().SpiritName ); _rulePromptsRead = true; }
		if( _rulePrompts is not null && _rulePrompts.IsMatch( decision.Prompt ) ) return (_innerPolicy ??= Policies.Create( Inner, _rnd.Next() )).Choose( game, decision );
		JsonObject save = game.Save();
		var (round, phase) = (game.GameState.RoundNumber, game.GameState.Phase);
		// The Invader phase to look past: this round's, or next round's if this round's is over.
		int target = (phase is Phase.Slow ? round + 1 : round) + phases - 1;
		// With SharedSeeds, the same continuation seeds for every option (same reshuffles, same random picks).
		if( Halving && options.Length > 2 ) {
			var (chosen, halvedMeans, halvedEffects) = ChooseByHalving( options, save, target );
			Note( halvedMeans, _lastSds, _lastCounts, Array.IndexOf( options, chosen ) );
			Record( game, decision, round, phase, options, halvedMeans, chosen, halvedEffects );
			return chosen;
		}
		int[] seeds = [.. Enumerable.Range( 0, rolloutsPerOption ).Select( _ => _rnd.Next() )];
		string best = options[0];
		double bestMean = double.NegativeInfinity;
		var means = new double[options.Length];
		var sds = new double[options.Length];
		var counts = new int[options.Length];
		double[][]? effects = RecordDecisions ? [.. options.Select( _ => new double[EffectTally.Names.Length] )] : null;
		for( int i = 0; i < options.Length; ++i ) {
			string option = options[i];
			var values = new List<double>();
			foreach( int s in seeds ) values.Add( Rollout( (JsonObject)save.DeepClone(), option, SharedSeeds ? s : _rnd.Next(), target, effects?[i] ) );
			double mean = means[i] = values.Average();
			sds[i] = Sd( values, mean ); counts[i] = values.Count;
			if( effects is not null ) for( int k = 0; k < effects[i].Length; ++k ) effects[i][k] /= seeds.Length;
			if( mean > bestMean ) { bestMean = mean; best = option; }
		}
		Note( means, sds, counts, Array.IndexOf( options, best ) );
		Record( game, decision, round, phase, options, means, best, effects );
		return best;
	}

	// What the search found out about how much its decisions mattered (the "too simple" measure, plan step 3): a decision
	// mattered when its chosen option beats its worst by more than twice the standard error of that difference.
	int _searched, _mattered;
	double _spreadSum;
	double[] _lastSds = [];
	int[] _lastCounts = [];
	public SearchSummary Summary => new( _searched, _mattered, _searched == 0 ? 0 : _spreadSum / _searched );

	static double Sd( List<double> v, double mean ) => v.Count < 2 ? 0 : Math.Sqrt( v.Sum( x => (x - mean) * (x - mean) ) / (v.Count - 1) );

	void Note( double[] means, double[] sds, int[] counts, int chosen ) {
		int worst = Enumerable.Range( 0, means.Length ).MinBy( o => means[o] );
		double diff = means[chosen] - means[worst];
		double se = Math.Sqrt( sds[chosen] * sds[chosen] / Math.Max( 1, counts[chosen] ) + sds[worst] * sds[worst] / Math.Max( 1, counts[worst] ) );
		++_searched;
		if( diff > 2 * se && diff > 0 ) ++_mattered;
		_spreadSum += diff;
	}

	void Record( AgentGame game, DecisionSnapshot decision, int round, Phase phase, string[] options, double[] means, string chosen, double[][]? effects = null ) {
		if( !RecordDecisions ) return;
		GameState gs = game.GameState;
		ActionScope.Initialize( gs.RootScope );
		Spirit spirit = gs.Spirits.Single();
		// What the continuations' own policy would pick here (a fresh one, so the game's random stream is untouched): the
		// baseline a learned continuation policy has to beat.
		string inner = Policies.Create( Inner, 0 ).Choose( game, decision );
		Decisions.Add( System.Text.Json.JsonSerializer.Serialize( new {
			round, phase = phase.ToString(), prompt = decision.Prompt, options, means, chosen, inner, effects,
			energy = spirit.Energy, hand = spirit.Hand.Select( c => c.Title ).ToArray(), f = Features( gs ), lands = GameRunner.LandSnapshot( gs ),
			lf = LandFeatures.Snapshot( gs ), cards = CardsWithReach( gs, spirit )
		} ) );
	}

	/// <summary> What a card declares about itself (no effect: that is code): for predicting what an option will do. </summary>
	static object[] CardsWithReach( GameState gs, Spirit spirit ) {
		var reach = CardReach.ForHand( gs );
		return [.. spirit.Hand.Concat( spirit.InPlay ).Distinct().Select( c => CardInfo( c, reach[c.Title] ) )];
	}

	static object CardInfo( PowerCard c, double[] reach ) => new {
		reach,
		title = c.Title, cost = c.Cost, speed = c.Speed.ToString(), filter = c.TargetFilter, range = c.RangeText,
		target = c.LandOrSpirit.ToString(), type = c.PowerType.ToString(), elements = c.Elements.ToDictionary( kv => kv.Key.ToString(), kv => kv.Value ),
	};

	/// <summary>
	/// SELFPLAY_DECISIONS=&lt;folder&gt;: every searched decision (prompt, options, each option's mean score, the choice) is kept
	/// and written per game by the runner: training data for a policy that copies the search.
	/// </summary>
	public static readonly string? DecisionsDir = Environment.GetEnvironmentVariable( "SELFPLAY_DECISIONS" ) is { Length: > 0 } d ? d : null;
	static bool RecordDecisions => DecisionsDir is not null;
	public List<string> Decisions { get; } = [];

	/// <summary>
	/// Sequential halving (on by default; SELFPLAY_HALVING=0 for the flat search): the same total of continuations as the flat
	/// search (options x n), spent in ceil(log2 options) rounds; after each round the better half of the options (by mean so
	/// far) goes on. Close options get many continuations, clearly bad ones few. 2026-12-12, against flat: River look:8 60/100
	/// against 53 and held-out 110/200 against 102; Lightning look:16 63/100 against 53 (flat look:32: 60).
	/// </summary>
	public static bool Halving { get; set; } = Environment.GetEnvironmentVariable( "SELFPLAY_HALVING" ) != "0";

	/// <summary> The choice, and each option's mean over the continuations it got (options dropped early have fewer). </summary>
	(string, double[], double[][]?) ChooseByHalving( string[] options, JsonObject save, int target ) {
		int budget = options.Length * rolloutsPerOption;
		int rounds = (int)Math.Ceiling( Math.Log2( options.Length ) );
		var sum = options.ToDictionary( o => o, _ => 0.0 );
		var count = options.ToDictionary( o => o, _ => 0 );
		var sumsq = options.ToDictionary( o => o, _ => 0.0 );
		var effect = RecordDecisions ? options.ToDictionary( o => o, _ => new double[EffectTally.Names.Length] ) : null;
		List<string> alive = [.. options];
		for( int r = 0; r < rounds && alive.Count > 1; ++r ) {
			int each = Math.Max( 1, budget / (alive.Count * rounds) );
			foreach( string option in alive )
				for( int i = 0; i < each; ++i ) {
					double v = Rollout( (JsonObject)save.DeepClone(), option, _rnd.Next(), target, effect?[option] );
					sum[option] += v; sumsq[option] += v * v;
					++count[option];
				}
			alive = [.. alive.OrderByDescending( o => sum[o] / count[o] ).Take( (alive.Count + 1) / 2 )];
		}
		_lastCounts = [.. options.Select( o => count[o] )];
		_lastSds = [.. options.Select( o => count[o] < 2 ? 0 : Math.Sqrt( Math.Max( 0, (sumsq[o] - sum[o] * sum[o] / count[o]) / (count[o] - 1) ) ) )];
		return (alive[0], [.. options.Select( o => sum[o] / count[o] )],
			effect is null ? null : [.. options.Select( o => effect[o].Select( x => x / count[o] ).ToArray() )]);
	}

	/// <param name="effectSum"> If given, what the spirit's actions did in this continuation is added to it (see <see cref="EffectTally"/>). </param>
	double Rollout( JsonObject save, string option, int rolloutSeed, int targetRound, double[]? effectSum = null )
		=> Task.Run( () => { // its own execution context: ActionScope is ambient, and the real game's must not change
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			AgentGame copy = AgentGame.Restore( save );
			if( !SaveInRollouts ) copy.KeepCheckpoints = false; // played out and thrown away
			copy.Quiet = true; // nobody reads its alerts
			long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
			var rnd = new Random( rolloutSeed );
			Determinize.Reshuffle( copy.GameState, rnd );
			if( TraceRollouts ) Console.Error.WriteLine( $"rollout start: {option} seed {rolloutSeed}" );
			var tally = effectSum is null ? null : new EffectTally();
			if( tally is not null ) { ActionScope.Initialize( copy.GameState.RootScope ); tally.Observe( copy.GameState ); }
			copy.Select( copy.GetDecision()!.Version, option );
			IPolicy policy = Policies.Create( Inner, rnd.Next() );
			for( int k = 0; k < GameRunner.MaxDecisions && copy.GetDecision() is { } next; ++k ) {
				GameState g = copy.GameState;
				if( tally is not null ) { ActionScope.Initialize( g.RootScope ); tally.Observe( g ); }
				if( g.RoundNumber > targetRound || g.RoundNumber == targetRound && g.Phase == Phase.Slow ) break;
				long c0 = System.Diagnostics.Stopwatch.GetTimestamp();
				string pick = policy.Choose( copy, next );
				if( TraceRollouts ) Console.Error.WriteLine( $"  {next.Prompt} -> {pick}" );
				if( Profile ) Interlocked.Add( ref ChooseTicks, System.Diagnostics.Stopwatch.GetTimestamp() - c0 );
				copy.Select( next.Version, pick );
			}
			ActionScope.Initialize( copy.GameState.RootScope );
			if( tally is not null ) {
				tally.Observe( copy.GameState );
				for( int e = 0; e < effectSum!.Length; ++e ) effectSum[e] += tally.Sum[e];
			}
			long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
			double value = Evaluate( copy.GameState );
			if( Profile ) {
				Interlocked.Add( ref RestoreTicks, t1 - t0 );
				Interlocked.Add( ref PlayTicks, t2 - t1 );
				Interlocked.Add( ref EvalTicks, System.Diagnostics.Stopwatch.GetTimestamp() - t2 );
				Interlocked.Increment( ref Rollouts );
			}
			return value;
		} ).GetAwaiter().GetResult();

	/// <summary> SELFPLAY_TRACE_ROLLOUTS=1: each continuation's option and picks to stderr (for a continuation that never ends). </summary>
	static readonly bool TraceRollouts = Environment.GetEnvironmentVariable( "SELFPLAY_TRACE_ROLLOUTS" ) == "1";

	/// <summary> SELFPLAY_ROLLOUT_CHECKPOINTS=1: continuations save checkpoints as a real game does (off: ~15% faster). </summary>
	public static readonly bool SaveInRollouts = Environment.GetEnvironmentVariable( "SELFPLAY_ROLLOUT_CHECKPOINTS" ) == "1";

	/// <summary> SELFPLAY_PROFILE=1: time spent restoring, playing and scoring continuations (summed over threads). </summary>
	public static readonly bool Profile = Environment.GetEnvironmentVariable( "SELFPLAY_PROFILE" ) == "1";
	public static long RestoreTicks, PlayTicks, EvalTicks, Rollouts, ChooseTicks;
	public static string ProfileSummary() {
		double f = System.Diagnostics.Stopwatch.Frequency;
		return $"rollouts {Rollouts}: restore {RestoreTicks / f:F1} s, play {PlayTicks / f:F1} s (inner policy {ChooseTicks / f:F1} s), evaluate {EvalTicks / f:F1} s";
	}

	/// <summary>
	/// How good the board looks just after an Invader phase (higher is better): a weighted sum of hand-picked features, the
	/// weights fitted to self-play games (see <see cref="LoadWeights"/>). Each weight is in
	/// <see cref="Weights"/>, which SELFPLAY_EVAL ("name=value,...") can change for tuning:
	/// - the game's result, if it ended (win +Terminal, loss -Terminal; 100 by default);
	/// - Blight on the island (blight), and once the Blight card has flipped (flipped: the next run-out loses);
	/// - Invaders, Explorer / Town / City (explorer, town, city): future damage, and in the way of a fear victory; in lands
	///   the next Ravage hits, ravage more if their attack (after Defend) will blight the land; in lands the next Build hits,
	///   build more (a Town or City is coming);
	/// - Dahan (dahan); fear cards earned (fearCard) and fear in the pool (fear);
	/// - presence on the island (presence) and destroyed (destroyed); the engine: energy and card plays a turn (energy, plays);
	/// - sacred sites uncounted past 2 (sitesAll) and Dahan in sacred-site lands (guarded): weight 0 unless set, for spirits
	///   whose sacred sites defend (Vital Strength); Energy saved (bank) and Dahan in lands with presence (armed): weight 0
	///   unless set, for spirits that fight with Dahan or save up for costly cards (Thunderspeaker); elements a turn from the
	///   presence tracks (elements): weight 0 unless set, for spirits whose tracks give elements more than Energy (Downpour);
	/// - coverage: lands with presence (lands), sacred sites up to 2 (sites), invaded lands beyond range 1 of all presence
	///   (unreached); cards in hand (hand) and owned, played ones too (cards);
	/// - Invaders a fear victory at this Terror Level still needs gone (block); Blight left on the Blight card (pool), and
	///   once it has flipped (poolFlipped); the round (round: a control when fitting weights, no use in a search).
	/// </summary>
	/// <summary>
	/// The score of a continuation that ends the game: +Terminal for a win, -Terminal for a loss (SELFPLAY_TERMINAL). 100, about
	/// five standard deviations of ordinary board scores; at 1000 one lost continuation in 8 outweighed everything else.
	/// 2026-12-11, 100 against 1000: Sun Bright look:16 70/100 against 50, River look:8 held-out 102/200 against 96, Lightning
	/// look:16 29/45 against 25 (and 27 at look:32).
	/// </summary>
	public static readonly double Terminal = double.TryParse( Environment.GetEnvironmentVariable( "SELFPLAY_TERMINAL" ), out double t ) ? t : 100;

	public static double Evaluate( GameState gs ) {
		if( gs.Result is { } over ) return over.Result == GameOverResult.Victory ? Terminal : -Terminal;
		var w = WeightsFor( gs.Spirits.Single().SpiritName );
		return Features( gs ).Sum( f => w[f.Key] * f.Value );
	}

	/// <summary> The spirit's own weights (<see cref="SpiritWeights"/>) if it has them and SELFPLAY_SPIRIT_WEIGHTS isn't "0", else <see cref="Weights"/>. </summary>
	public static IReadOnlyDictionary<string, double> WeightsFor( string spirit )
		=> UseSpiritWeights && _spiritWeights.TryGetValue( spirit, out var w ) ? w : Weights;

	static readonly bool UseSpiritWeights = Environment.GetEnvironmentVariable( "SELFPLAY_SPIRIT_WEIGHTS" ) != "0";

	/// <summary>
	/// Per-spirit weights, for spirits where another set won clearly more on held-out seeds (SELFPLAY_EVAL still applies).
	/// "vf1": fitted (valuefit) to the search's own values, the chosen option's mean, over 35,835 decisions of all 37 spirits
	/// at look:8 (seeds 61-70), 2026-12-12. Worse than the defaults overall (look:4, seeds 41-60: 164 wins against 191), but
	/// for Wounded Waters 23 wins against 12 over three seed sets (look:4 41-60 and 81-100, look:8 1-25).
	/// Vital Strength: the defaults with its own changes (hand-set, 2026-12-11: sacred sites everywhere, fear, cards; 9 of 50
	/// against 4-6).
	/// </summary>
	public static readonly IReadOnlyDictionary<string, string> SpiritWeights = new Dictionary<string, string> {
		["Wounded Waters Bleeding"] = Vf1,
		["Vital Strength of the Earth"] = "sitesAll=3,guarded=1,fearCard=5,fear=2,unreached=1,cards=4",
	};

	const string Vf1 = "armed=-0.915,bank=-0.261,blight=3.252,block=-0.109,build=6.362,cards=-0.063,city=15.691,dahan=1.890,destroyed=-2.661,"
		+ "elements=0.777,energy=0.284,explorer=2.489,fear=2.648,fearCard=12.868,flipped=7.367,guarded=0.393,hand=-0.587,lands=-0.273,"
		+ "plays=3.164,pool=3.687,poolFlipped=-3.011,presence=3.963,ravage=1.664,sites=4.992,sitesAll=-2.847,town=7.807,unreached=-1.886";

	static readonly Dictionary<string, IReadOnlyDictionary<string, double>> _spiritWeights
		= SpiritWeights.ToDictionary( kv => kv.Key, kv => (IReadOnlyDictionary<string, double>)LoadWeights( kv.Value ) );

	/// <summary> What <see cref="Evaluate"/> weighs, by weight name, signed so that a positive weight means "good". </summary>
	public static Dictionary<string, double> Features( GameState gs ) {
		Spirit spirit = gs.Spirits.Single();
		var f = Weights.Keys.ToDictionary( k => k, _ => 0.0 );
		foreach( Space s in gs.Spaces_Existing ) {
			f["blight"] -= s.Blight.Count;
			int attack = 0, count = 0;
			foreach( HumanToken t in s.InvaderTokens() ) {
				int n = s[t];
				attack += n * t.Attack;
				count += n;
				f[t.Class == Human.City ? "city" : t.Class == Human.Town ? "town" : "explorer"] -= n;
			}
			if( count > 0 && Matches( gs.InvaderDeck.Ravage, s ) && attack - s.Defend.Count >= 2 ) f["ravage"] -= 1;
			if( count > 0 && Matches( gs.InvaderDeck.Build, s ) ) f["build"] -= 1;
			f["dahan"] += s.Sum( Human.Dahan );
			f["presence"] += spirit.Presence.CountOn( s );
		}
		if( gs.BlightCard.CardFlipped ) {
			f["flipped"] = -1;
			f["poolFlipped"] = gs.BlightCard.BlightCount;
		}
		f["pool"] = gs.BlightCard.BlightCount;
		// Pieces between the island and a fear victory at this Terror Level (1: any Invader, 2: Towns and Cities, 3: Cities).
		int tl = gs.Fear.TerrorLevel;
		f["block"] = -gs.Spaces_Existing.Sum( s => s.Sum( Human.City ) + (tl <= 2 ? s.Sum( Human.Town ) : 0) + (tl <= 1 ? s.Sum( Human.Explorer ) : 0) );
		Fear fear = gs.Fear;
		f["fearCard"] = fear.ResolvedCardCount + fear.ActivatedCards.Count;
		f["fear"] = fear.EarnedFear;
		f["destroyed"] = -spirit.Presence.Destroyed.Count;
		// Board coverage: lands with presence, and invaded lands out of range 1 of all presence (powers can't reach them).
		Space[] lands = [.. spirit.Presence.Lands];
		f["lands"] = lands.Length;
		f["sites"] = Math.Min( 2, lands.Count( spirit.Presence.IsSacredSite ) );
		f["sitesAll"] = lands.Count( spirit.Presence.IsSacredSite );
		f["guarded"] = lands.Where( spirit.Presence.IsSacredSite ).Sum( l => l.Sum( Human.Dahan ) );
		var reach = lands.Concat( lands.SelectMany( l => l.Adjacent ) ).ToHashSet();
		f["unreached"] = -gs.Spaces_Existing.Count( s => s.HasInvaders() && !reach.Contains( s ) );
		f["hand"] = spirit.Hand.Count;
		f["cards"] = spirit.Hand.Count + spirit.DiscardPile.Count + spirit.InPlay.Count;
		f["energy"] = spirit.Presence.EnergyPerTurn;
		f["bank"] = spirit.Energy;
		f["elements"] = spirit.Presence.TrackElements.Sum( kv => kv.Value );
		f["armed"] = lands.Sum( l => l.Sum( Human.Dahan ) );
		f["plays"] = spirit.Presence.CardPlayPerTurn;
		f["round"] = gs.RoundNumber;
		return f;
	}

	/// <summary> The evaluation's weights: these defaults, changed by SELFPLAY_EVAL ("name=value,...", inherited by workers). </summary>
	public static readonly IReadOnlyDictionary<string, double> Weights = LoadWeights();

	static Dictionary<string, double> LoadWeights( string over = "" ) {
		// Fitted (scripts/fit_eval.py) to 300 River games played with an earlier fit, look:8:rules3:2 (2026-12-11); the
		// hand-set weights before them: blight 10, flipped 40, explorer 1, town 2.5, city 4, ravage 8, build 2, dahan 1,
		// fearCard 6, fear 0.5, presence 2, destroyed 4, energy 1, plays 2, the rest 0.
		var w = new Dictionary<string, double> {
			["blight"] = 1.932, ["flipped"] = 1.805, ["explorer"] = 1.629, ["town"] = 3.992, ["city"] = 8.459, ["ravage"] = 0, ["build"] = 2.548,
			["dahan"] = 0, ["fearCard"] = 1.458, ["fear"] = 0.834, ["presence"] = 0, ["destroyed"] = 0, ["energy"] = 1.416, ["plays"] = 4.713,
			["lands"] = 1.026, ["sites"] = 1.136, ["unreached"] = 3.982, ["hand"] = 0, ["cards"] = 1.324, ["block"] = 0.682, ["pool"] = 0.878,
			["poolFlipped"] = 0, ["round"] = 0, ["sitesAll"] = 0, ["guarded"] = 0,
			["bank"] = 0, ["armed"] = 0, ["elements"] = 0,
		};
		foreach( string pair in (over + "," + Environment.GetEnvironmentVariable( "SELFPLAY_EVAL" )).Split( ',', StringSplitOptions.RemoveEmptyEntries ) ) {
			string[] kv = pair.Split( '=' );
			if( kv.Length != 2 || !w.ContainsKey( kv[0].Trim() ) ) throw new ArgumentException( $"SELFPLAY_EVAL: bad entry '{pair}'. Names: {string.Join( ", ", w.Keys )}" );
			w[kv[0].Trim()] = double.Parse( kv[1], System.Globalization.CultureInfo.InvariantCulture );
		}
		return w;
	}

	static bool Matches( InvaderSlot slot, Space s ) => slot.Cards.Any( card => card.MatchesCard( s ) );
}
