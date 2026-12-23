using System.Diagnostics;
using SpiritIsland.Agent;
using SpiritIsland.Log;

namespace SpiritIsland.SelfPlay;

/// <summary> Plays games headlessly with a policy and records one <see cref="GameRecord"/> each. </summary>
public static class GameRunner {

	public const int MaxDecisions = 20_000;

	/// <summary>
	/// Plays one game to the end on the calling thread. ActionScope is ambient (AsyncLocal), so call this from its own
	/// task - <see cref="RunAll"/> does - never from two games interleaved on one context.
	/// </summary>
	/// <param name="trace">If given, receives each decision and the choice made (for replaying one seed verbosely).</param>
	public static GameRecord PlayOne( Setup setup, string policyName, int gameSeed, int agentSeed, Action<string>? trace = null ) {
		var sw = Stopwatch.StartNew();
		int decisions = 0, options = 0;
		string? error = null;
		AgentGame? game = null;
		IPolicy? policy = null;
		var meter = new PowerMeter();
		var features = new List<Dictionary<string, double>>();
		List<object[]> lands = [];
		List<object> landFeatures = [];
		try {
			game = new AgentGame( new NewGameRequest( setup.Spirit, setup.Board, gameSeed, setup.Adversary, setup.Level ) );
			game.GameState.NewLogEntry += e => {
				if( e is ExceptionEntry ex ) { error ??= Describe( ex.Ex ); trace?.Invoke( "    EXCEPTION: " + ex.Ex ); }
				else if( trace is not null && e.Level <= LogLevel.Info ) trace( "    log: " + e.Msg( LogLevel.Info ) );
			};
			policy = Policies.Create( policyName, agentSeed );
			int shownRound = 0, featuresRound = 0;
			while( game.GetDecision() is { } d ) {
				if( ++decisions > MaxDecisions ) { error = $"Not finished after {MaxDecisions} decisions."; break; }
				options += d.Options.Length;
				meter.Observe( game.GameState );
				if( trace is not null && game.GameState.RoundNumber != shownRound ) { // the board, once a round
					shownRound = game.GameState.RoundNumber;
					ActionScope.Initialize( game.GameState.RootScope );
					trace( $"    board: {game.GameState.Tokens}  | blight card {game.GameState.BlightCard.BlightCount}{(game.GameState.BlightCard.CardFlipped ? " (flipped)" : "")}" );
				}
				if( FeaturesDir is not null && game.GameState.RoundNumber != featuresRound ) { // the board at the start of each round
					featuresRound = game.GameState.RoundNumber;
					ActionScope.Initialize( game.GameState.RootScope );
					features.Add( LookaheadPolicy.Features( game.GameState ) );
					lands.Add( LandSnapshot( game.GameState ) );
					landFeatures.Add( LandFeatures.Snapshot( game.GameState ) );
				}
				// (AgentGame gives a repeated option text a " [n]" suffix)
				if( DupesDir is not null && d.Options.Where( o => System.Text.RegularExpressions.Regex.IsMatch( o, @" \[\d+\]$" ) ).ToArray() is { Length: > 0 } dupes )
					File.AppendAllText( Path.Combine( DupesDir, $"dupes-{Environment.ProcessId}.txt" ),
						$"{setup.Spirit}\t{gameSeed}\t{decisions}\t{d.Prompt}\t{string.Join( " | ", dupes )}{Environment.NewLine}" );
				if( DumpAt is { } dump && decisions == dump.At ) // SELFPLAY_DUMP_AT=<decision>,<file>: the checkpoint there, for finding an engine bug
					File.WriteAllText( dump.File, game.Save().ToJsonString() );
				string choice = policy.Choose( game, d );
				trace?.Invoke( $"[{decisions}] {d.Prompt}  ({d.Options.Length} options) -> {choice}" );
				game.Select( d.Version, choice );
			}
		} catch( Exception ex ) {
			error ??= Describe( ex );
			trace?.Invoke( "    EXCEPTION (outside the engine, e.g. in the policy): " + ex );
		}
		if( LookaheadPolicy.Profile ) trace?.Invoke( "    profile: " + LookaheadPolicy.ProfileSummary() + $", game {sw.ElapsedMilliseconds / 1000.0:F1} s" );
		GameRecord rec = Record( setup, policyName, gameSeed, agentSeed, game, decisions, options, sw.ElapsedMilliseconds, error )
			with { Powers = meter.Score, PowerCards = meter.Cards, PowerTiers = meter.Tiers, PowersByRound = meter.ByRound, EnergyByRound = meter.EnergyByRound };
		if( LookaheadPolicy.DecisionsDir is { } decisionsDir && policy is LookaheadPolicy { Decisions.Count: > 0 } searched ) {
			Directory.CreateDirectory( decisionsDir );
			string file = new string( setup.Spirit.Where( char.IsLetter ).ToArray() ) + "-" + gameSeed + ".jsonl";
			File.WriteAllLines( Path.Combine( decisionsDir, file ), searched.Decisions.Prepend(
				System.Text.Json.JsonSerializer.Serialize( new { spirit = setup.Spirit, seed = gameSeed, result = rec.Result, rounds = rec.Rounds, effectNames = EffectTally.Names, reachNames = CardReach.Names } ) ) );
		}
		if( FeaturesDir is not null && features.Count > 0 ) WriteFeatures( setup, gameSeed, rec, features, lands, landFeatures );
		return policy is IReportsSearch { Summary: var s } ? rec with { Searched = s.Searched, Mattered = s.Mattered, MeanSpread = s.MeanSpread } : rec;
	}

	/// <summary> SELFPLAY_FEATURES=&lt;folder&gt;: each game writes the evaluation's features at the start of every round, with
	/// the game's result, one JSON line per round (for fitting <see cref="LookaheadPolicy"/>'s weights). </summary>
	static readonly (int At, string File)? DumpAt = Environment.GetEnvironmentVariable( "SELFPLAY_DUMP_AT" ) is { } d && d.Split( ',', 2 ) is [var n, var f] ? (int.Parse( n ), f) : null;
	/// <summary> SELFPLAY_DUPES=&lt;folder&gt;: decisions where the engine offered the same option text twice (AgentGame numbers the
	/// repeats " [2]") go to dupes-&lt;pid&gt;.txt there. Front ends that match picks by text can't tell such options apart
	/// (Starlight's two "Pick element" slots). </summary>
	static readonly string? DupesDir = Environment.GetEnvironmentVariable( "SELFPLAY_DUPES" ) is { Length: > 0 } dupesDir ? dupesDir : null;
	static readonly string? FeaturesDir =Environment.GetEnvironmentVariable( "SELFPLAY_FEATURES" ) is { Length: > 0 } dir ? dir : null;

	static void WriteFeatures( Setup setup, int gameSeed, GameRecord rec, List<Dictionary<string, double>> features, List<object[]> lands, List<object> landFeatures ) {
		Directory.CreateDirectory( FeaturesDir! );
		string name = new string( setup.Spirit.Where( char.IsLetter ).ToArray() ) + "-" + gameSeed + ".jsonl";
		File.WriteAllLines( Path.Combine( FeaturesDir!, name ), features.Select( ( f, i ) => System.Text.Json.JsonSerializer.Serialize( new {
			spirit = setup.Spirit, seed = gameSeed, result = rec.Result, rounds = rec.Rounds, fearCards = rec.FearCardsEarned, f, lands = lands[i], lf = landFeatures[i]
		} ) ) );
	}

	/// <summary> Per land, for designing position-aware features offline: label, terrain, Explorers, Towns, Cities, Dahan,
	/// Blight, own presence, Defend, whether the face-up Ravage / Build card matches it, and its neighbours. </summary>
	internal static object[] LandSnapshot( GameState gs ) {
		Spirit spirit = gs.Spirits.Single();
		bool M( InvaderSlot slot, Space s ) => slot.Cards.Any( c => c.MatchesCard( s ) );
		return [.. gs.Spaces_Existing.Where( s => !s.SpaceSpec.IsOcean ).Select( s => new {
			l = s.SpaceSpec.Label, t = new[] { Terrain.Mountain, Terrain.Jungle, Terrain.Sands, Terrain.Wetland }.FirstOrDefault( s.SpaceSpec.Is ).ToString(),
			e = s.Sum( Human.Explorer ), tw = s.Sum( Human.Town ), c = s.Sum( Human.City ), d = s.Sum( Human.Dahan ),
			b = s.Blight.Count, p = spirit.Presence.CountOn( s ), df = s.Defend.Count,
			r = M( gs.InvaderDeck.Ravage, s ), bu = M( gs.InvaderDeck.Build, s ),
			adj = s.Adjacent.Where( a => !a.SpaceSpec.IsOcean ).Select( a => a.SpaceSpec.Label ).ToArray()
		} )];
	}

	static GameRecord Record( Setup setup, string policy, int gameSeed, int agentSeed, AgentGame? game, int decisions, int options, long ms, string? error ) {
		GameState? gs = game?.GameState;
		if( gs is null )
			return new GameRecord( setup, policy, gameSeed, agentSeed, "Error", "", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, decisions, options, ms, error );

		ActionScope.Initialize( gs.RootScope ); // state is read through the ambient scope
		GameOverLogEntry? over = gs.Result;
		string result = over is null || over.Result == GameOverResult.None ? "Error" : over.Result.ToString();
		if( over is null && error is null ) error = "Engine stopped without a result.";
		GameScore score = GameScore.Of( gs );
		Fear fear = gs.Fear;
		return new GameRecord( setup, policy, gameSeed, agentSeed, result, over?.Cause ?? "",
			score.Difficulty, score.Total, score.InvaderCardsInDeck, score.InvaderCardsOut, score.Dahan, score.Blight,
			fear.ResolvedCardCount + fear.ActivatedCards.Count, fear.EarnedFear, fear.TerrorLevel,
			gs.RoundNumber, decisions, options, ms, error );
	}

	/// <summary> The real exception (not the reflection or task wrapper around it) and the first frame in our own code. </summary>
	public static string Describe( Exception ex ) {
		while( ex is System.Reflection.TargetInvocationException or AggregateException && ex.InnerException is not null )
			ex = ex.InnerException;
		if( Environment.GetEnvironmentVariable( "SELFPLAY_STACK" ) is { Length: > 0 } )
			Console.Error.WriteLine( ex ); // the whole stack, for finding an engine bug
		string[] frames = ex.StackTrace?.Split( '\n' ).Select( l => l.Trim() ).Where( l => l.Length > 0 ).ToArray() ?? [];
		string frame = frames.FirstOrDefault( l => l.StartsWith( "at SpiritIsland" ) ) ?? frames.FirstOrDefault() ?? "(no stack)";
		frame = System.Text.RegularExpressions.Regex.Replace( frame, @" in .*[\\/]", " in " ); // drop the source path, keep file:line
		return $"{ex.GetType().Name}: {ex.Message} @ {frame}";
	}

	/// <summary>
	/// Plays every (setup, seed) pair, several at once, and hands each record to <paramref name="onRecord"/> as it
	/// finishes (from one thread at a time). A game that runs past <paramref name="timeout"/> is recorded as a Timeout
	/// and abandoned: its task cannot be stopped, but it holds no lock and nothing else waits on it.
	/// </summary>
	public static async Task RunAll( IReadOnlyList<Setup> setups, IReadOnlyList<int> seeds, string policy, int threads,
		TimeSpan timeout, Action<GameRecord> onRecord, CancellationToken cancel = default ) {

		var gate = new SemaphoreSlim( threads );
		var sink = new object();
		var running = new List<Task>();
		foreach( Setup setup in setups )
			foreach( int seed in seeds ) {
				await gate.WaitAsync( cancel );
				if( cancel.IsCancellationRequested ) break;
				running.Add( Task.Run( async () => {
					try {
						Task<GameRecord> play = Task.Run( () => PlayOne( setup, policy, seed, AgentSeedFor( seed ) ) );
						GameRecord rec;
						try {
							rec = await play.WaitAsync( timeout, cancel );
						} catch( TimeoutException ) {
							rec = new GameRecord( setup, policy, seed, AgentSeedFor( seed ), "Timeout", "", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
								(long)timeout.TotalMilliseconds, $"Still running after {timeout.TotalSeconds:0}s" );
						}
						lock( sink ) onRecord( rec );
					} catch( OperationCanceledException ) {
					} finally {
						gate.Release();
					}
				}, CancellationToken.None ) );
				running.RemoveAll( t => t.IsCompleted );
			}
		await Task.WhenAll( running );
	}

	/// <summary> The agent's seed is derived from the game seed, so a (game seed) alone reproduces a game. </summary>
	public static int AgentSeedFor( int gameSeed ) => gameSeed;
}
