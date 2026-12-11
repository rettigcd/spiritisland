using System.Diagnostics;
using System.Globalization;
using SpiritIsland.Agent;
using SpiritIsland.SelfPlay;

// Self-play runner: plays a matrix of setups x seeds headlessly with a policy, one CSV row per game,
// aggregates to the console. See docs/self-play/plan.md.

if( args is ["--worker"] ) return WorkerPool.RunWorker(); // a child of the runner: jobs on stdin, results on stdout

var opts = Args.Parse( args );
if( opts.ContainsKey( "help" ) || args.Length == 0 ) { Console.WriteLine( Args.Usage ); return 0; }

if( opts.ContainsKey( "list" ) ) {
	Console.WriteLine( "Spirits:\n  " + string.Join( "\n  ", GameSetup.Spirits ) );
	Console.WriteLine( "Boards: " + string.Join( ", ", GameSetup.Boards ) );
	Console.WriteLine( "Adversaries:\n  " + string.Join( "\n  ", GameSetup.Adversaries.Select( a => $"{a.Key}: levels {string.Join( ",", a.Value )}" ) ) );
	return 0;
}

string policy = opts.GetValueOrDefault( "policy", "random" );
if( opts.TryGetValue( "payoff", out string? payoff ) ) {
	if( payoff is not ("survival" or "progress" or "powers") ) throw new ArgumentException( $"--payoff is 'survival', 'progress' or 'powers', not '{payoff}'." );
	Environment.SetEnvironmentVariable( Payoff.EnvVar, payoff ); // worker processes inherit it
	Payoff.Progress = payoff == "progress";
	Payoff.Powers = payoff == "powers";
}
Policies.Create( policy, 0 ); // fail fast on an unknown name

if( opts.ContainsKey( "replay" ) ) {
	// One game, every decision to the console: for diagnosing a seed the CSV flagged.
	Setup one = Args.Setups( opts ).Single();
	int seed = Args.Seeds( opts ).Single();
	GameRecord r = await Task.Run( () => GameRunner.PlayOne( one, policy, seed, GameRunner.AgentSeedFor( seed ), Console.WriteLine ) );
	Console.WriteLine();
	Console.WriteLine( GameRecord.Header );
	Console.WriteLine( r.ToCsv() );
	return 0;
}

Setup[] setups = Args.Setups( opts );
int[] seeds = Args.Seeds( opts );
int threads = int.Parse( opts.GetValueOrDefault( "threads", Environment.ProcessorCount.ToString( CultureInfo.InvariantCulture ) ), CultureInfo.InvariantCulture );

if( opts.ContainsKey( "engine-table" ) ) return EngineTable.Run( Args.Setups( opts ) ); // step 9: innate tiers vs hand, costs vs energy

if( opts.ContainsKey( "openings" ) ) { // step 5: beam search over round-1 openings, rollouts by --policy
	int Opt( string key, int dflt ) => int.Parse( opts.GetValueOrDefault( key, dflt.ToString( CultureInfo.InvariantCulture ) ), CultureInfo.InvariantCulture );
	var search = new OpeningSearch( Opt( "rollouts", 8 ), Opt( "beam", 4 ), Opt( "final", 64 ), policy, Opt( "opening-rounds", 1 ) ) {
		Only = opts.TryGetValue( "only", out string? only ) ? new System.Text.RegularExpressions.Regex( only ) : null
	};
	return OpeningsRun.Run( setups, seeds, search, threads, opts.GetValueOrDefault( "out", $"openings-{DateTime.Now:yyyyMMdd-HHmmss}.csv" ) );
}
var timeout = TimeSpan.FromSeconds( double.Parse( opts.GetValueOrDefault( "timeout", "300" ), CultureInfo.InvariantCulture ) );
long maxBytes = (long)(double.Parse( opts.GetValueOrDefault( "max-memory", "2" ), CultureInfo.InvariantCulture ) * (1L << 30));
string outPath = opts.GetValueOrDefault( "out", $"selfplay-{DateTime.Now:yyyyMMdd-HHmmss}.csv" );

int total = setups.Length * seeds.Length;
Console.WriteLine( $"{total} games ({setups.Length} setups x {seeds.Length} seeds), policy '{policy}', {threads} at a time -> {Path.GetFullPath( outPath )}" );

var records = new List<GameRecord>();
var sw = Stopwatch.StartNew();
using( var csv = new StreamWriter( outPath ) ) {
	csv.WriteLine( GameRecord.Header );
	var lastProgress = Stopwatch.StartNew();
	using var cancel = new CancellationTokenSource();
	Console.CancelKeyPress += ( _, e ) => { e.Cancel = true; cancel.Cancel(); }; // Ctrl+C: stop starting games, keep what's done
	void OnRecord( GameRecord rec ) {
		records.Add( rec );
		csv.WriteLine( rec.ToCsv() );
		if( lastProgress.Elapsed.TotalSeconds >= 10 ) {
			csv.Flush();
			Console.Error.WriteLine( $"  {records.Count}/{total} done, {sw.Elapsed:hh\\:mm\\:ss}" );
			lastProgress.Restart();
		}
	}
	if( opts.ContainsKey( "in-process" ) ) // faster to start, but an engine crash ends the run
		await GameRunner.RunAll( setups, seeds, policy, threads, timeout, OnRecord, cancel.Token );
	else
		await WorkerPool.RunAll( from s in setups from seed in seeds select new Job( s, policy, seed, GameRunner.AgentSeedFor( seed ) ),
			threads, timeout, maxBytes, OnRecord, cancel.Token );
}

foreach( string line in Summary.Lines( records ) ) Console.WriteLine( line );
Console.WriteLine( $"{records.Count} games in {sw.Elapsed:hh\\:mm\\:ss}, {records.Count( r => !r.Finished )} error/crash/timeout" );
return 0;

static class Args {

	public const string Usage = """
		SpiritIsland.SelfPlay - plays games headlessly and records one CSV row per game.

		  --list                         spirits, boards and adversaries
		  --spirits <a;b;...|all>        spirit names (';' or ',' between)        [River Surges in Sunlight]
		  --boards <A,B,...>             one board per game (solo)                [A]
		  --adversaries <none;England:0-2;Sweden:1>                               [none]
		  --seeds <1-100|3,7,9>          game seeds; each one fixes the shuffles  [1-10]
		  --policy <random>              who decides                              [random]
		  --payoff <survival|progress>   what a search maximizes: progress counts a fear card as much as a
		                                 round survived                            [survival]
		  --threads <n>                  games at once                            [cores]
		  --timeout <seconds>            per game, recorded as Timeout            [300]
		  --max-memory <GB>              per worker process, recorded as OutOfMemory [2]
		  --in-process                   no worker processes: an engine crash ends the run
		  --out <file.csv>               one row per game                         [selfplay-<time>.csv]
		  --replay                       one setup, one seed: print every decision
		  --engine-table                 step 9: per spirit, tracks, starting hand, energy to play k cards, and the
		                                 starting cards that reach each innate tier (markdown)
		  --openings                     step 5: per setup and seed, beam-search the round-1 opening (growth,
		                                 presence, cards played); --policy plays everything else  
		    --rollouts <n>               per option, while searching              [8]
		    --beam <n>                   lines kept at each opening decision      [4]
		    --final <n>                  fresh rollouts scoring each finalist     [64]
		    --opening-rounds <n>         rounds the opening covers                [1]
		    --only <regex>               try only matching options (where any match): a strategy to test
		""";

	public static Dictionary<string, string> Parse( string[] args ) {
		var d = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		for( int i = 0; i < args.Length; ++i ) {
			if( !args[i].StartsWith( "--" ) ) throw new ArgumentException( $"Unexpected '{args[i]}'. Try --help." );
			string key = args[i][2..];
			bool hasValue = i + 1 < args.Length && !args[i + 1].StartsWith( "--" );
			d[key] = hasValue ? args[++i] : "";
		}
		return d;
	}

	static string[] List( string s ) => s.Split( [';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

	public static Setup[] Setups( Dictionary<string, string> o ) {
		string spiritArg = o.GetValueOrDefault( "spirits" ) ?? o.GetValueOrDefault( "spirit" ) ?? "River Surges in Sunlight";
		string[] spirits = spiritArg.Equals( "all", StringComparison.OrdinalIgnoreCase ) ? GameSetup.Spirits : List( spiritArg );
		string[] boards = List( o.GetValueOrDefault( "boards" ) ?? o.GetValueOrDefault( "board" ) ?? "A" );
		var advs = new List<(string?, int)>();
		foreach( string a in List( o.GetValueOrDefault( "adversaries" ) ?? o.GetValueOrDefault( "adversary" ) ?? "none" ) ) {
			if( a.Equals( "none", StringComparison.OrdinalIgnoreCase ) ) { advs.Add( (null, 0) ); continue; }
			string[] p = a.Split( ':' );
			foreach( int level in p.Length == 1 ? [0] : Range( p[1] ) ) advs.Add( (p[0], level) );
		}
		Setup[] setups = [.. from s in spirits from b in boards from a in advs select new Setup( s, b, a.Item1, a.Item2 )];
		foreach( Setup s in setups.DistinctBy( s => (s.Adversary, s.Level, s.Spirit, s.Board) ) ) // validate names up front
			GameSetup.Build( new NewGameRequest( s.Spirit, s.Board, 1, s.Adversary, s.Level ) );
		return setups;
	}

	public static int[] Seeds( Dictionary<string, string> o )
		=> [.. List( o.GetValueOrDefault( "seeds" ) ?? o.GetValueOrDefault( "seed" ) ?? "1-10" ).SelectMany( Range )];

	static IEnumerable<int> Range( string s ) {
		string[] p = s.Split( '-' );
		int lo = int.Parse( p[0], CultureInfo.InvariantCulture );
		int hi = p.Length > 1 ? int.Parse( p[1], CultureInfo.InvariantCulture ) : lo;
		return Enumerable.Range( lo, hi - lo + 1 );
	}
}
