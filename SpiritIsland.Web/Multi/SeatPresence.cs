namespace SpiritIsland.Web.Multi;

/// <summary>
/// Who is at a table right now (docs/web-multi-player/plan.md, absent players). A seat is present while it has an event stream open, and for
/// <see cref="AbsentAfter"/> after it last did anything or its stream closed. It is only kept in memory: after the server restarts every seat is
/// given the full time again, so nobody is called absent for a restart.
/// </summary>
public sealed class SeatPresence {

	/// <summary> How long a seat that is not connected must have been quiet before the table may hand its seat to someone else. Set at startup. </summary>
	public TimeSpan AbsentAfter { get; set; } = TimeSpan.FromMinutes( 5 );

	/// <summary> The time, for tests to move on. </summary>
	public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;

	/// <summary> The seat did something (looked, acted, answered): it is here. </summary>
	public void Touch( string gameId, int seat ) {
		lock( _lock ) Entry( gameId, seat ).LastSeen = Clock();
	}

	/// <summary> The seat opened an event stream. </summary>
	public void Connect( string gameId, int seat ) {
		lock( _lock ) {
			Seat entry = Entry( gameId, seat );
			++entry.Streams;
			entry.LastSeen = Clock();
		}
	}

	/// <summary> The seat's event stream closed. </summary>
	public void Disconnect( string gameId, int seat ) {
		lock( _lock ) {
			Seat entry = Entry( gameId, seat );
			entry.Streams = Math.Max( 0, entry.Streams - 1 );
			entry.LastSeen = Clock();
		}
	}

	/// <summary> A new player has the seat: the time starts again. </summary>
	public void Reset( string gameId, int seat ) {
		lock( _lock ) {
			Seat entry = Entry( gameId, seat );
			entry.Streams = 0;
			entry.LastSeen = Clock();
		}
	}

	/// <summary> True when the seat has an event stream open. </summary>
	public bool IsConnected( string gameId, int seat ) { lock( _lock ) return 0 < Entry( gameId, seat ).Streams; }

	/// <summary> How long the seat has been away: zero while it is connected, otherwise the time since it was last seen. </summary>
	public TimeSpan AwayFor( string gameId, int seat ) {
		lock( _lock ) {
			Seat entry = Entry( gameId, seat );
			return 0 < entry.Streams ? TimeSpan.Zero : Clock() - entry.LastSeen;
		}
	}

	/// <summary> The seat has been away for at least <see cref="AbsentAfter"/>. </summary>
	public bool IsAbsent( string gameId, int seat ) => AbsentAfter <= AwayFor( gameId, seat );

	Seat Entry( string gameId, int seat ) {
		if( !_seats.TryGetValue( (gameId, seat), out Seat? entry ) )
			_seats[(gameId, seat)] = entry = new Seat { LastSeen = Clock() }; // (first seen now: a restart gives everybody the full time)
		return entry;
	}

	sealed class Seat {
		public DateTimeOffset LastSeen;
		public int Streams;
	}

	readonly object _lock = new();
	readonly Dictionary<(string, int), Seat> _seats = [];
}
