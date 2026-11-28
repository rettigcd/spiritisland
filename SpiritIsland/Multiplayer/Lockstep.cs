namespace SpiritIsland.Multiplayer;

/// <summary>
/// The part of the round every spirit is in. Strict lockstep means there is only ever one. TimePasses is where each spirit
/// answers its own time-passes prompts (for example Reclaim 1 instead of discard); a spirit with none is done at once.
/// </summary>
public enum SyncStep { Init, Growth, Fast, Invaders, Slow, TimePasses }

/// <summary> What happened when the last spirit finished a step: where the game was, and where it is now. </summary>
/// <param name="NewRound">True when this was the TimePasses-to-Growth move, where the engine must run the silent reset of Time Passes once.</param>
public record StepAdvance( SyncStep From, SyncStep To, bool NewRound );

/// <summary>
/// The sync rule for multiplayer: no spirit starts a step until every spirit has finished the previous one.
/// Holds the one game-wide step and a done flag per spirit (a spirit is identified by its seat, its index in
/// GameState.Spirits). Knows nothing about GameState. Who is waiting is derived from the flags, never stored.
/// Growth includes Play cards. Invaders is played by seat 0 alone (<see cref="InvaderSeat"/>) and is ended with
/// <see cref="FinishInvaders"/>, not by done flags. The round is Growth, Fast, Invaders, Slow, TimePasses, then Growth again.
/// </summary>
public class Lockstep {

	/// <summary> The seat that plays the Invader phase's decisions. </summary>
	public const int InvaderSeat = 0;

	public Lockstep( int spiritCount ) {
		if( spiritCount < 1 ) throw new ArgumentOutOfRangeException( nameof( spiritCount ) );
		_done = new bool[spiritCount];
	}

	public int SpiritCount => _done.Length;

	public SyncStep Step { get; private set; } = SyncStep.Init;

	public bool IsDone( int seat ) => _done[CheckSeat( seat )];

	/// <summary> Whether this seat has something it may do right now: not done with the step, or in Invaders, seat 0. </summary>
	public bool CanAct( int seat ) => Step == SyncStep.Invaders
		? CheckSeat( seat ) == InvaderSeat
		: !_done[CheckSeat( seat )];

	/// <summary> The seats the game is waiting on. Never empty: when the last one finishes the step moves on. </summary>
	public int[] WaitingOn => Step == SyncStep.Invaders
		? [InvaderSeat]
		: [.. Enumerable.Range( 0, _done.Length ).Where( i => !_done[i] )];

	/// <summary> Raised after the step changes. </summary>
	public event Action<SyncStep>? StepChanged;

	/// <summary> Raised when a spirit finishes a step, before any step change that results. </summary>
	public event Action<int>? SpiritDone;

	/// <summary>
	/// Marks the seat finished with the current step. If it was the last one, moves everyone to the next step
	/// and returns the move; otherwise returns null.
	/// </summary>
	public StepAdvance? MarkDone( int seat ) {
		if( Step == SyncStep.Invaders )
			throw new InvalidOperationException( "The Invader phase has no done flags; end it with FinishInvaders()." );
		if( _done[CheckSeat( seat )] )
			throw new InvalidOperationException( $"Seat {seat} is already done with {Step}." );

		_done[seat] = true;
		SpiritDone?.Invoke( seat );
		return _done.All( d => d ) ? MoveTo( Next( Step ) ) : null;
	}

	/// <summary>
	/// Takes back a seat's done flag: another spirit's action is waiting for this spirit's answer, so the step cannot end until it has given
	/// it. Does nothing if the seat is not done.
	/// </summary>
	public void Reopen( int seat ) {
		if( Step == SyncStep.Invaders )
			throw new InvalidOperationException( "The Invader phase has no done flags." );
		_done[CheckSeat( seat )] = false;
	}

	/// <summary> Seat 0 has played the last Invader step: move on to Slow. </summary>
	public StepAdvance FinishInvaders() {
		if( Step != SyncStep.Invaders )
			throw new InvalidOperationException( $"Not in the Invader phase (it is {Step})." );
		return MoveTo( SyncStep.Slow );
	}

	static SyncStep Next( SyncStep step ) => step switch {
		SyncStep.Init => SyncStep.Growth,
		SyncStep.Growth => SyncStep.Fast,
		SyncStep.Fast => SyncStep.Invaders,
		SyncStep.Slow => SyncStep.TimePasses,
		SyncStep.TimePasses => SyncStep.Growth,
		_ => throw new InvalidOperationException( $"{step} has no done flags." ),
	};

	#region Json

	/// <summary> [ step, [ done flag for each seat ] ] </summary>
	public JsonArray ToJson() => new( (int)Step, new JsonArray( _done.Select( d => (JsonNode)d ).ToArray() ) );

	/// <summary> Puts the step and the done flags back as they were saved. Raises no events. </summary>
	public void RestoreFromJson( JsonArray json ) {
		var done = json[1]!.AsArray();
		if( done.Count != _done.Length )
			throw new InvalidOperationException( $"The save has {done.Count} spirits but this game has {_done.Length}." );
		Step = (SyncStep)json[0]!.GetValue<int>();
		for( int i = 0; i < _done.Length; ++i )
			_done[i] = done[i]!.GetValue<bool>();
	}

	#endregion Json

	StepAdvance MoveTo( SyncStep next ) {
		var advance = new StepAdvance( Step, next, NewRound: Step == SyncStep.TimePasses );
		Step = next;
		Array.Clear( _done );
		StepChanged?.Invoke( next );
		return advance;
	}

	int CheckSeat( int seat ) => (uint)seat < (uint)_done.Length ? seat : throw new ArgumentOutOfRangeException( nameof( seat ) );

	readonly bool[] _done;
}
