using System.Collections.Concurrent;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Oracle;

/// <summary> What a decide call came to. The endpoint layer maps these to status codes. </summary>
public abstract record DecideOutcome {
	public sealed record Ok( OracleResponse Response ) : DecideOutcome;
	public sealed record NotFound : DecideOutcome;
	/// <summary> The client built on an older checkpoint. <see cref="Current"/> is where the game really is, with no picks pending. </summary>
	public sealed record Stale( OracleResponse Current ) : DecideOutcome;
	public sealed record BadPick( string Message ) : DecideOutcome;
}

/// <summary>
/// The stateless oracle (docs/WebClient-Plan.md): each call loads the game's checkpoint, replays the client's picks, and
/// reports the next decision. When the replay crosses an action boundary the new checkpoint is saved and the picks it
/// absorbed are dropped from the response.
/// </summary>
public sealed class OracleService( IGameFiles files ) {

	/// <exception cref="ArgumentException">the request names something that doesn't exist</exception>
	public async Task<OracleResponse> CreateAsync( NewGameRequest request ) {
		GameConfiguration config = GameSetup.Configure( request );
		SessionState state = await Task.Run( () => OracleSession.Start( config ) ); // own execution context: ActionScope is ambient
		var record = new GameRecord( files.NewId(), config, CheckpointVersion: 1, state.Checkpoint, Log: Latest( state.LogCompleted ) );
		files.Write( record );
		return Respond( record, state, state.Picks );
	}

	public async Task<DecideOutcome> DecideAsync( string id, DecideRequest request ) {
		SemaphoreSlim gate = _gates.GetOrAdd( id, _ => new SemaphoreSlim( 1, 1 ) ); // one request at a time per game
		await gate.WaitAsync();
		try {
			GameRecord? record = files.Read( id );
			if( record is null ) return new DecideOutcome.NotFound();

			string[] locked = record.Over ? [] : record.LockedPicks ?? [];
			if( request.CheckpointVersion != record.CheckpointVersion ) {
				// (where the game really is: with the picks that drew cards, if there are any, so the player is back at those cards)
				SessionState current = await Task.Run( () => OracleSession.Resume( record, record.Over ? record.FinishingPicks! : locked ) );
				return new DecideOutcome.Stale( Respond( record, current, record.Over ? [] : current.Picks ) );
			}
			if( record.Over && request.Picks.Length > 0 )
				return new DecideOutcome.BadPick( "The game is over." );

			// Picks that drew cards can't be undone: picks that leave them out are answered as if the player had kept them.
			bool undoRefused = !request.Picks.Take( locked.Length ).SequenceEqual( locked ) || request.Picks.Length < locked.Length;
			string[] picks = undoRefused ? locked : request.Picks;

			SessionState state;
			try {
				state = await Task.Run( () => OracleSession.Resume( record, record.Over ? record.FinishingPicks! : picks ) );
			}
			catch( InvalidPickException ex ) {
				return new DecideOutcome.BadPick( ex.Message );
			}

			string[] lockedNow = state.Picks[..state.LockedPicks];
			if( !record.Over && state.Result is not null ) {
				record = record with { CheckpointVersion = record.CheckpointVersion + 1, Checkpoint = state.Checkpoint, Over = true, FinishingPicks = state.Picks, Log = Latest( [.. record.Log ?? [], .. state.LogCompleted] ), LockedPicks = null };
				files.Write( record );
			}
			else if( !record.Over && state.CheckpointMoved ) {
				record = record with { CheckpointVersion = record.CheckpointVersion + 1, Checkpoint = state.Checkpoint, Log = Latest( [.. record.Log ?? [], .. state.LogCompleted] ), LockedPicks = lockedNow };
				files.Write( record );
			}
			else if( !record.Over && lockedNow.Length > locked.Length ) { // these picks have just drawn cards
				record = record with { LockedPicks = lockedNow };
				files.Write( record );
			}
			OracleResponse response = Respond( record, state, record.Over ? [] : state.Picks );
			return new DecideOutcome.Ok( undoRefused ? response with { Note = UndoRefused } : response );
		}
		finally {
			gate.Release();
		}
	}

	/// <summary> The island's geometry and the spirits' rules as of the game's checkpoint; null if there is no such game. </summary>
	public async Task<StaticView?> StaticAsync( string id ) {
		SemaphoreSlim gate = _gates.GetOrAdd( id, _ => new SemaphoreSlim( 1, 1 ) );
		await gate.WaitAsync();
		try {
			GameRecord? record = files.Read( id );
			return record is null ? null : ( await Task.Run( () => OracleSession.Resume( record, record.Over ? record.FinishingPicks! : [] ) ) ).Static;
		}
		finally {
			gate.Release();
		}
	}

	/// <summary> Up to here is the log of what happened before the checkpoint; the lines after it are the action in progress. </summary>
	static OracleResponse Respond( GameRecord record, SessionState state, string[] picks )
		=> new( record.Id, record.CheckpointVersion, picks, state.Static.StaticVersion, state.View, state.Decision, state.Result,
			[.. record.Log?.TakeLast( SentLogLines ) ?? [], .. state.LogPending], LockedPicks: picks.Length == 0 ? 0 : state.LockedPicks );

	/// <summary> Said when picks that drew cards were left out (see <see cref="GameRecord.LockedPicks"/>). </summary>
	public const string UndoRefused = "You have seen the power cards you drew, so the picks that drew them can't be undone.";

	/// <summary> The most lines kept in the saved game: enough for a whole game, choices included, so it can be read back. </summary>
	const int MaxLogLines = 3000;
	/// <summary> The most saved lines sent with each response (the action in progress adds its own): what a player scrolls back through. </summary>
	const int SentLogLines = 600;
	static LogLineView[] Latest( IEnumerable<LogLineView> lines ) => [.. lines.TakeLast( MaxLogLines )];

	readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new();
}
