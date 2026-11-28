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
				T result = await call( game );
				return (result, record with { Version = game.Version, Game = game.Save(), Over = game.Result is not null });
			} );
			files.Write( saved );
			if( !JsonNode.DeepEquals( record.Game, saved.Game ) ) hub?.Publish( id ); // (watchers are told when the game is different, not when it was only looked at)
			return result;
		}
		finally {
			gate.Release();
		}
	}

	static string NewToken() => Convert.ToHexString( RandomNumberGenerator.GetBytes( 16 ) ).ToLowerInvariant();

	readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new();
}
