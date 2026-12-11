using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SpiritIsland.Agent;

namespace SpiritIsland.SelfPlay;

/// <summary>
/// Step 5, the openings table: a beam search over one game's round-1 opening choices (growth, where presence goes, which
/// cards are played; see <see cref="IsOpening"/>). Everything else - power targets, pushes, later rounds - is played by the
/// rollout policy, so an opening is judged with the downstream play held fixed.
/// <para>
/// At each opening decision every option of every line in the beam is scored by <see cref="Rollouts"/> rollouts (unseen cards
/// reshuffled each time), and the best <see cref="Beam"/> lines go on. The finished lines, plus the line the rollout policy
/// would have played itself (the yardstick), are then scored again with <see cref="FinalRollouts"/> fresh rollouts: picking the
/// best of many noisy scores favours the lucky ones, and fresh samples remove that bias.
/// </para>
/// </summary>
public sealed partial class OpeningSearch( int rollouts, int beam, int finalRollouts, string rolloutPolicy, int rounds = 1 ) {

	public int Rollouts { get; } = rollouts;
	public int Beam { get; } = beam;
	public int FinalRollouts { get; } = finalRollouts;
	public string RolloutPolicy { get; } = rolloutPolicy;
	/// <summary> How many rounds the opening covers. </summary>
	public int Rounds { get; } = rounds;

	/// <summary>
	/// Restricts the search to a given strategy: at an opening decision, only the options this matches are tried (a decision with
	/// no matching option is left alone). E.g. the author's River: growth 2 every round, presence only from the card-play track.
	/// The rest - lands, cards - is still searched, so the result is the best line within that strategy.
	/// </summary>
	public Regex? Only { get; init; }

	/// <summary> The choices that make an opening: growth, presence placement and card plays in the first <see cref="Rounds"/> rounds. </summary>
	/// With <see cref="Payoff.Powers"/>, also the engine's card choices: which deck to draw from, which card to keep or forget.
	public bool IsOpening( GameState gs, DecisionSnapshot d ) => gs.RoundNumber <= Rounds && (
		d.Prompt.StartsWith( "Select Growth" ) || d.Prompt.StartsWith( "Select Presence to place" ) || d.Prompt.StartsWith( "Play power card" )
		|| Payoff.Powers && IsEngineDecision( d.Prompt ) );

	/// <summary> The engine's decisions: growth, presence placement, card plays, and card draws (which deck, which card to keep or forget). </summary>
	public static bool IsEngineDecision( string prompt ) =>
		prompt.StartsWith( "Select Growth" ) || prompt.StartsWith( "Select Presence to place" ) || prompt.StartsWith( "Play power card" )
		|| prompt.StartsWith( "Which type do you wish to draw" )
		|| prompt.StartsWith( "Select" ) && prompt.EndsWith( "Power Card" ) || prompt.StartsWith( "Select power card to forget" );

	/// <summary>
	/// An opening pick with the land taken out ("2 energy => A4" is "2 energy"; lands differ from game to game) and without the
	/// " [2]" that tells apart options with the same text.
	/// </summary>
	public static string Abstract( string pick ) => Duplicate().Replace( LandPart().Replace( pick, "" ), "" );

	[GeneratedRegex( @" => \S+$" )]
	private static partial Regex LandPart();

	[GeneratedRegex( @" \[\d+\]$" )]
	private static partial Regex Duplicate();

	sealed record Line( string Save, string[] Picks, double Mean, PowerMeter? Meter );

	/// <summary> Searches one game's openings. Lines come back best first; the rollout policy's own line is marked. </summary>
	public IReadOnlyList<OpeningResult> Search( Setup setup, int gameSeed ) => Task.Run( () => {
		var rnd = new Random( gameSeed );
		var game = new AgentGame( new NewGameRequest( setup.Spirit, setup.Board, gameSeed, setup.Adversary, setup.Level ) );
		IPolicy filler = Policies.Create( RolloutPolicy, gameSeed ); // the non-opening decisions between opening ones
		PowerMeter? meter = Payoff.Powers ? new PowerMeter() : null;
		AdvanceToOpening( game, filler, [], meter: meter );
		string start = game.Save().ToJsonString();
		PowerMeter? startMeter = meter?.Clone();

		// The yardstick: the rollout policy's own opening.
		var own = new List<string>();
		AdvanceToOpening( game, filler, own, playOpenings: true, meter: meter );
		string ownEnd = game.Save().ToJsonString();
		var lines = new List<Line> { new( start, [], 0, startMeter ) };
		while( true ) {
			var next = new List<Line>();
			bool expanded = false;
			foreach( Line line in lines ) {
				AgentGame g = AgentGame.Restore( JsonNode.Parse( line.Save )!.AsObject() );
				if( g.GetDecision() is not { } d || !IsOpening( g.GameState, d ) ) { next.Add( line ); continue; }
				expanded = true;
				string[] allowed = Only is null ? d.Options : [.. d.Options.Where( o => Only.IsMatch( o ) )];
				if( allowed.Length == 0 ) allowed = d.Options;
				// For the engine, where presence goes matters little next to which track it leaves: one land per track slot.
				if( Payoff.Powers ) allowed = [.. allowed.GroupBy( Abstract ).Select( g => g.First() )];
				foreach( string option in allowed ) {
					double mean = Enumerable.Range( 0, Rollouts )
						.Average( _ => FlatMonteCarloPolicy.Rollout( JsonNode.Parse( line.Save )!.AsObject(), option, rnd.Next(), RolloutPolicy, line.Meter ) );
					AgentGame child = AgentGame.Restore( JsonNode.Parse( line.Save )!.AsObject() );
					PowerMeter? childMeter = line.Meter?.Clone();
					childMeter?.Observe( child.GameState );
					child.Select( child.GetDecision()!.Version, option );
					AdvanceToOpening( child, Policies.Create( RolloutPolicy, rnd.Next() ), [], meter: childMeter );
					next.Add( new Line( child.Save().ToJsonString(), [.. line.Picks, option], mean, childMeter ) );
				}
			}
			lines = [.. next.OrderByDescending( l => l.Mean ).Take( Beam )];
			if( !expanded ) break;
		}

		// Fresh scores for the finalists and the yardstick.
		var results = lines.Select( l => Score( l.Save, l.Picks, false, rnd, l.Meter ) ).ToList();
		results.Add( Score( ownEnd, [.. own], true, rnd, meter ) );
		return (IReadOnlyList<OpeningResult>)[.. results.OrderByDescending( r => r.Mean )];
	} ).GetAwaiter().GetResult();

	OpeningResult Score( string save, string[] picks, bool isOwn, Random rnd, PowerMeter? meter ) {
		double[] samples = [.. Enumerable.Range( 0, FinalRollouts ).Select( _ => FlatMonteCarloPolicy.Rollout( JsonNode.Parse( save )!.AsObject(), null, rnd.Next(), RolloutPolicy, meter ) )];
		double mean = samples.Average();
		double sd = samples.Length < 2 ? 0 : Math.Sqrt( samples.Sum( x => (x - mean) * (x - mean) ) / (samples.Length - 1) );
		return new OpeningResult( picks, isOwn, mean, sd / Math.Sqrt( samples.Length ), samples.Count( x => x >= 1_000_000 ), samples.Length );
	}

	/// <summary>
	/// Plays the non-opening decisions with <paramref name="filler"/> until the next opening decision (or, with
	/// <paramref name="playOpenings"/>, plays those too, recording them, until round 1 is over).
	/// </summary>
	void AdvanceToOpening( AgentGame game, IPolicy filler, List<string> openingPicks, bool playOpenings = false, PowerMeter? meter = null ) {
		for( int k = 0; k < GameRunner.MaxDecisions && game.GetDecision() is { } d; ++k ) {
			meter?.Observe( game.GameState );
			bool opening = IsOpening( game.GameState, d );
			if( opening && !playOpenings ) return;
			if( !opening && game.GameState.RoundNumber > Rounds ) return;
			string pick = filler.Choose( game, d );
			if( opening ) openingPicks.Add( pick );
			game.Select( d.Version, pick );
		}
	}
}

/// <summary> One opening line: its picks, whether it is the rollout policy's own, and its fresh score. </summary>
/// <param name="Mean"> Mean <see cref="Payoff"/>: 10,000 per invader card drawn before the loss, 1,000,000+ for a win. </param>
/// <param name="Se"> Standard error of <paramref name="Mean"/>. </param>
public record OpeningResult( string[] Picks, bool IsOwn, double Mean, double Se, int Wins, int Rollouts ) {
	public double Cards => Mean / 10_000;
}

/// <summary> Runs <see cref="OpeningSearch"/> over setups x seeds: a CSV row per line found, a summary per spirit to the console. </summary>
public static class OpeningsRun {

	public const string Header = "spirit,board,adversary,level,gameSeed,rank,own,cards,se,wins,rollouts,picks";

	public static int Run( Setup[] setups, int[] seeds, OpeningSearch search, int threads, string outPath ) {
		var jobs = new System.Collections.Concurrent.ConcurrentQueue<(Setup Setup, int Seed)>( from s in setups from seed in seeds select (s, seed) );
		int total = jobs.Count, done = 0;
		var found = new List<(Setup Setup, int Seed, IReadOnlyList<OpeningResult> Lines)>();
		object gate = new();
		ThreadPool.SetMinThreads( Math.Max( 4 * threads, 32 ), Math.Max( 4 * threads, 32 ) ); // each job blocks on its rollouts' tasks
		var sw = System.Diagnostics.Stopwatch.StartNew();
		using var csv = new StreamWriter( outPath );
		csv.WriteLine( Header );
		Console.WriteLine( $"{total} openings searches ({search.Rounds} round(s)), rollouts {search.Rollouts}/option, beam {search.Beam}, final {search.FinalRollouts}, policy '{search.RolloutPolicy}', {threads} at a time -> {Path.GetFullPath( outPath )}" );
		var workers = Enumerable.Range( 0, threads ).Select( _ => new Thread( () => {
			while( jobs.TryDequeue( out var job ) ) {
				IReadOnlyList<OpeningResult> lines;
				try { lines = search.Search( job.Setup, job.Seed ); }
				catch( Exception ex ) { lock( gate ) Console.Error.WriteLine( $"  {job.Setup.Spirit} #{job.Seed}: {GameRunner.Describe( ex )}" ); continue; }
				lock( gate ) {
					found.Add( (job.Setup, job.Seed, lines) );
					for( int i = 0; i < lines.Count; ++i ) {
						OpeningResult r = lines[i];
						csv.WriteLine( string.Join( ",", Csv( job.Setup.Spirit ), job.Setup.Board, job.Setup.Adversary ?? "", job.Setup.Level, job.Seed, i + 1,
							r.IsOwn ? 1 : 0, F( r.Cards ), F( r.Se / 10_000 ), r.Wins, r.Rollouts, Csv( string.Join( " | ", r.Picks ) ) ) );
					}
					csv.Flush();
					Console.Error.WriteLine( $"  {++done}/{total} done, {sw.Elapsed:hh\\:mm\\:ss}" );
				}
			}
		} ) { IsBackground = true } ).ToList();
		workers.ForEach( w => w.Start() );
		workers.ForEach( w => w.Join() );

		static string Abstract( string pick ) => OpeningSearch.Abstract( pick );
		foreach( var spirit in found.GroupBy( f => f.Setup.Label ).OrderBy( g => g.Key ) ) {
			Console.WriteLine( spirit.Key );
			var gains = new List<double>();
			int clear = 0;
			foreach( var (_, seed, lines) in spirit.OrderBy( f => f.Seed ) ) {
				OpeningResult best = lines[0], own = lines.Single( l => l.IsOwn );
				double gain = best.Cards - own.Cards, se = Math.Sqrt( best.Se * best.Se + own.Se * own.Se ) / 10_000;
				gains.Add( gain );
				if( gain > 2 * se ) ++clear;
				Console.WriteLine( $"  #{seed,-3} best {best.Cards,5:0.00}+-{best.Se / 10_000:0.00} (wins {best.Wins}/{best.Rollouts})  own {own.Cards,5:0.00}+-{own.Se / 10_000:0.00}  {(best.IsOwn ? "(own is best)" : string.Join( " | ", best.Picks.Select( Abstract ) ))}" );
			}
			Console.WriteLine( $"  best opening beats the policy's own by {gains.Average():0.00} invader cards on average; clearly (2 SE) in {clear} of {gains.Count} games" );
			// What the best lines chose, pick by pick (lands taken out): growth, then each presence's track, then cards.
			var bestLines = spirit.Select( f => f.Lines[0].Picks.Select( Abstract ).ToArray() ).ToArray();
			for( int i = 0; i < bestLines.Max( b => b.Length ); ++i ) {
				var choices = bestLines.Where( b => i < b.Length ).GroupBy( b => b[i] ).OrderByDescending( g => g.Count() );
				Console.WriteLine( $"  pick {i + 1,2}: " + string.Join( "; ", choices.Select( g => $"{g.Count()}x {g.Key}" ) ) );
			}
		}
		Console.WriteLine( $"{found.Count} of {total} searches in {sw.Elapsed:hh\\:mm\\:ss}" );
		return 0;
	}

	static string F( double x ) => x.ToString( "0.000", System.Globalization.CultureInfo.InvariantCulture );
	static string Csv( string s ) => s.Contains( ',' ) || s.Contains( '"' ) ? "\"" + s.Replace( "\"", "\"\"" ) + "\"" : s;
}
