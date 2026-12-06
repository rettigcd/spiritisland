using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using SpiritIsland.Multiplayer;
using SpiritIsland.Web.Oracle;

namespace SpiritIsland.Web.Multi;

/// <summary>
/// Runs calls on multiplayer games (docs/web-multi-player/plan.md, step 1). Nothing stays in memory between calls: each call takes the
/// game's own lock, loads the saved game, runs in its own execution context (<see cref="ActionScope"/> is ambient), and saves the game
/// again before the lock is released. Any number of games run at the same time; calls to one game run one at a time.
/// </summary>
public sealed class MultiGameHost( IMultiGameFiles files, ChangeHub? hub = null ) {

	/// <summary> Builds the game for <paramref name="config"/> (one spirit and one board per seat), saves it and returns its record. </summary>
	public Task<MultiGameRecord> CreateAsync( GameConfiguration config, string[] seatNames )
		=> CreateAsync( config, [.. seatNames.Select( n => new SeatRecord( NewToken(), n ) )] );

	/// <summary> The same, for seats that already have their tokens (the lobby's), and optionally the id the lobby had. </summary>
	public async Task<MultiGameRecord> CreateAsync( GameConfiguration config, SeatRecord[] seats, string? id = null ) {
		if( config.Spirits is null || config.Spirits.Length != seats.Length )
			throw new ArgumentException( "There must be one seat for each spirit." );
		JsonObject save = await Task.Run( () => {
			var game = new MultiplayerGame( GameSetup.Builder.BuildGame( config ) );
			ActionScope.Initialize( game.GameState.RootScope );
			return game.Save();
		} );
		var record = new MultiGameRecord( id ?? files.NewId(), config, seats, Version: 0, save );
		files.Write( record );
		return record;
	}

	/// <summary> How long another spirit's action may wait for a spirit before the action's owner may answer for it (null: the engine's 2 minutes). Set at startup. </summary>
	public TimeSpan? PendingTimeout { get; set; }

	/// <summary> The time the games use (null: the real time). A test sets it to move time on. </summary>
	public Func<DateTimeOffset>? Clock { get; set; }

	/// <summary>
	/// Changes what the record holds besides the game (the seats), under the game's own lock so it cannot overlap a call that is running on the
	/// game. <paramref name="change"/> returns the new record. Returns null if there is no such game.
	/// </summary>
	public async Task<T?> UpdateRecordAsync<T>( string id, Func<MultiGameRecord, (MultiGameRecord Record, T Result)> change ) where T : class {
		SemaphoreSlim gate = _gates.GetOrAdd( id, _ => new SemaphoreSlim( 1, 1 ) );
		await gate.WaitAsync();
		try {
			MultiGameRecord? record = files.Read( id );
			if( record is null ) return null;
			(MultiGameRecord changed, T result) = change( record );
			if( !ReferenceEquals( changed, record ) ) { files.Write( changed ); hub?.Publish( id ); }
			return result;
		}
		finally {
			gate.Release();
		}
	}

	/// <summary> The record as last saved; null if there is no such game. </summary>
	public MultiGameRecord? Find( string id ) => files.Read( id );

	/// <summary>
	/// Runs <paramref name="call"/> on the saved game and saves the game afterwards, even when nothing seems to have changed (a spirit
	/// that only looks at its menu can still have moved the step or its done flag). Returns null if there is no such game.
	/// </summary>
	public async Task<T?> RunAsync<T>( string id, Func<MultiplayerGame, Task<T>> call ) where T : class {
		SemaphoreSlim gate = _gates.GetOrAdd( id, _ => new SemaphoreSlim( 1, 1 ) );
		await gate.WaitAsync();
		try {
			MultiGameRecord? record = files.Read( id );
			if( record is null ) return null;
			(T result, MultiGameRecord saved) = await Task.Run( async () => {
				(MultiplayerGame game, _) = MultiplayerGameFile.FromJson( record.ToJson(), GameSetup.Builder ); // also sets up ActionScope here
				if( PendingTimeout is TimeSpan timeout ) game.PendingTimeout = timeout;
				if( Clock is not null ) game.Clock = Clock;
				game.RefuseLivePrompts = true; // nobody waits for a prompt here: one that is asked outside an action built from picks is an error, not a hang
				int before = game.Version;
				T result = await call( game );
				TableLogLine[] log = [.. ( record.Log ?? [] ), .. LogOf( game.CommittedSince( before ) )];
				return (result, record with { Version = game.Version, Game = game.Save(), Over = record.Over || game.Result is not null, OverOutcome = record.OverOutcome ?? game.Result?.Result.ToString(), OverCause = record.OverCause ?? game.Result?.Cause, Log = log[Math.Max( 0, log.Length - MultiGameRecord.MaxLogLines )..] });
			} );
			files.Write( saved );
			if( !JsonNode.DeepEquals( record.Game, saved.Game ) ) hub?.Publish( id ); // (watchers are told when the game is different, not when it was only looked at)
			return result;
		}
		finally {
			gate.Release();
		}
	}

	/// <summary> The lines a player is shown for what these commits logged (see <see cref="View.LogFilter"/>). </summary>
	public static IEnumerable<TableLogLine> LogOf( IEnumerable<CommittedAction> commits )
		=> commits.SelectMany( c => ( c.Action.Length == 0 ? [] : new[] { new TableLogLine( c.Version, c.Seat, "other", c.Action, c.Step ) } ) // (what the spirit chose to do, then what it caused)
			.Concat( c.Entries.Select( View.LogFilter.From ).OfType<View.LogLineView>().Where( l => l.Text.Length > 0 ).Select( l => new TableLogLine( c.Version, c.Seat, l.Kind, l.Text, c.Step, l.Move, l.Invader, l.Notice ) ) ) );

	static string NewToken() => Convert.ToHexString( RandomNumberGenerator.GetBytes( 16 ) ).ToLowerInvariant();

	readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new();
}
