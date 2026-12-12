using System.Diagnostics;
using System.Text.Json;

namespace SpiritIsland.SelfPlay;

/// <summary> One game to play, as sent to a worker process. </summary>
public record Job( Setup Setup, string Policy, int GameSeed, int AgentSeed );

/// <summary>
/// Plays games in child processes ("--worker"), one game at a time each, so an engine bug that kills the process (a stack
/// overflow can't be caught in .NET) costs one game, recorded as a Crash, not the run. A game past the timeout is killed with
/// its process and recorded as a Timeout; one whose process passes the memory cap likewise, as OutOfMemory (a game stuck in a
/// loop grows its history without end: four such once took 77 GB). A dead worker is replaced.
/// </summary>
public static class WorkerPool {

	const string ResultPrefix = "@@result ";

	/// <summary> The worker side: reads one <see cref="Job"/> per stdin line, plays it, writes one result line per job. </summary>
	public static int RunWorker() {
		string? line;
		while( (line = Console.In.ReadLine()) is not null ) {
			Job job = JsonSerializer.Deserialize<Job>( line )!;
			GameRecord rec = Task.Run( () => GameRunner.PlayOne( job.Setup, job.Policy, job.GameSeed, job.AgentSeed ) ).Result;
			Console.Out.WriteLine( ResultPrefix + JsonSerializer.Serialize( rec ) );
			Console.Out.Flush();
		}
		return 0;
	}

	public static async Task RunAll( IEnumerable<Job> jobs, int workers, TimeSpan timeout, long maxBytes, Action<GameRecord> onRecord, CancellationToken cancel ) {
		var queue = new Queue<Job>( jobs );
		var sink = new object();
		Job? Next() { lock( queue ) return cancel.IsCancellationRequested || queue.Count == 0 ? null : queue.Dequeue(); }

		async Task Drive() {
			Worker? w = null;
			try {
				while( Next() is { } job ) {
					w ??= Worker.Start();
					GameRecord rec = await w.Play( job, timeout, maxBytes );
					if( rec.Result is "Crash" or "Timeout" or "OutOfMemory" ) { w.Dispose(); w = null; }
					lock( sink ) onRecord( rec );
				}
			} finally {
				w?.Dispose();
			}
		}

		await Task.WhenAll( Enumerable.Range( 0, workers ).Select( _ => Task.Run( Drive ) ) );
	}

	sealed class Worker : IDisposable {

		readonly Process _p;
		readonly List<string> _stderr = [];

		Worker( Process p ) { _p = p; }

		public static Worker Start() {
			string self = Environment.ProcessPath!;
			var psi = new ProcessStartInfo {
				RedirectStandardInput = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true,
			};
			if( Path.GetFileNameWithoutExtension( self ).Equals( "dotnet", StringComparison.OrdinalIgnoreCase ) ) {
				psi.FileName = self; // run as "dotnet SpiritIsland.SelfPlay.dll"
				psi.ArgumentList.Add( typeof( WorkerPool ).Assembly.Location );
			} else
				psi.FileName = self;
			psi.ArgumentList.Add( "--worker" );
			// A worker plays one game on one thread at a time: server GC's per-core heaps only add memory
			// (Serpent seed 36 at look:16 peaked at 2.25 GB with it, 1.4 GB without).
			psi.Environment["DOTNET_gcServer"] = "0";
			var p = Process.Start( psi )!;
			var w = new Worker( p );
			p.ErrorDataReceived += ( _, e ) => { if( e.Data is not null ) lock( w._stderr ) if( w._stderr.Count < 2000 ) w._stderr.Add( e.Data.Trim() ); };
			p.BeginErrorReadLine();
			return w;
		}

		public async Task<GameRecord> Play( Job job, TimeSpan timeout, long maxBytes ) {
			var sw = Stopwatch.StartNew();
			await _p.StandardInput.WriteLineAsync( JsonSerializer.Serialize( job ) );
			await _p.StandardInput.FlushAsync();
			using var cts = new CancellationTokenSource( timeout );
			long peak = 0;
			bool overCap = false;
			using var stopWatching = new CancellationTokenSource();
			Task watch = Task.Run( async () => { // the memory cap
				try {
					while( !stopWatching.Token.IsCancellationRequested ) {
						await Task.Delay( 2000, stopWatching.Token );
						_p.Refresh();
						if( _p.HasExited ) return;
						peak = Math.Max( peak, _p.PrivateMemorySize64 );
						if( peak > maxBytes ) { overCap = true; cts.Cancel(); return; }
					}
				} catch( OperationCanceledException ) { } catch( InvalidOperationException ) { }
			} );
			try {
				while( true ) {
					string? line = await _p.StandardOutput.ReadLineAsync( cts.Token );
					if( line is null ) break; // the process died
					if( line.StartsWith( ResultPrefix ) )
						return JsonSerializer.Deserialize<GameRecord>( line[ResultPrefix.Length..] )!;
				}
			} catch( OperationCanceledException ) {
				return overCap
					? Failed( job, "OutOfMemory", $"Worker passed the memory cap ({maxBytes / (1L << 20)} MB) after {sw.Elapsed.TotalSeconds:0}s", sw.ElapsedMilliseconds )
					: Failed( job, "Timeout", $"Still running after {timeout.TotalSeconds:0}s", sw.ElapsedMilliseconds );
			} finally {
				stopWatching.Cancel();
				await watch;
			}
			_p.WaitForExit( 2000 );
			string err;
			lock( _stderr ) err = Summarize( _stderr );
			return Failed( job, "Crash", $"Worker process died (exit {(_p.HasExited ? _p.ExitCode : -1)}): {err}", sw.ElapsedMilliseconds );
		}

		/// <summary> A dead process's stderr: its first line ("Stack overflow.") and the first few distinct frames in our own code. </summary>
		static string Summarize( List<string> stderr ) {
			IEnumerable<string> ours = stderr
				.Where( l => l.StartsWith( "at SpiritIsland" ) )
				.Select( l => System.Text.RegularExpressions.Regex.Replace( l, @"\[\[.*?\]\]|\(.*", "" ) ) // generic args and parameters
				.Distinct().Take( 3 );
			return string.Join( " | ", stderr.Take( 1 ).Concat( ours ) );
		}

		static GameRecord Failed( Job job, string result, string error, long ms )
			=> new( job.Setup, job.Policy, job.GameSeed, job.AgentSeed, result, "", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, ms, error );

		public void Dispose() {
			try { if( !_p.HasExited ) _p.Kill( entireProcessTree: true ); } catch( InvalidOperationException ) { }
			_p.Dispose();
		}
	}
}
