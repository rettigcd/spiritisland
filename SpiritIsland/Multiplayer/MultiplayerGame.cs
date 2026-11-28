using SpiritIsland.SinglePlayer;

namespace SpiritIsland.Multiplayer;

/// <summary>
/// Several spirits playing one game, each acting on its own spirit at its own pace within a step, kept in step by
/// <see cref="Lockstep"/> (docs/multi-player/plan.md). It is stepwise only: there is no long-lived task per spirit. A driver calls
/// <see cref="AdvanceAsync"/> to get what a spirit can do next and <see cref="ChooseAsync"/> to do it, as it does with
/// <see cref="SoloGame"/>; a spirit that is done with the step gets a <see cref="MenuKind.Waiting"/> menu naming the spirits still working.
/// </summary>
/// <remarks>
/// Done: every step of the round (Init, Growth with Play cards, Fast, the Invader phase, Slow, TimePasses), the waiting menus, the lock,
/// the global version and the events, <see cref="Save"/>/<see cref="Load"/> at any action boundary, and <see cref="PromptTimeout"/> with
/// <see cref="MenuKind.Suspended"/>, and a Fast or Slow action that needs another spirit's decision (see below). Not yet (steps of
/// docs/multi-player/plan.md): replaying a spirit's picks against the newest state (step 3).
///
/// A Fast or Slow action, or an action of the Invader phase (seat 0 plays those), in a game of two or more spirits never asks another spirit's user while it holds the game. When it reaches a
/// decision of a spirit other than the one playing it, the action is undone and only its picks are kept (<see cref="PendingAction"/>); the
/// player gets a <see cref="MenuKind.Waiting"/> menu, and the spirit that must decide finds the decision in <see cref="QuestionsFor"/> (a side
/// channel next to its own menu: it may finish what it is doing first) and answers with <see cref="AnswerAsync"/>. The action is then run again
/// with the picks, until it needs another pick or finishes, when it is committed. A pick that no longer fits starts the action over. A
/// spirit that does not answer for <see cref="PendingTimeout"/> may be answered for by the spirit that started the action.
///
/// In the TimePasses step each spirit answers its own prompting time-passes actions (<see cref="IPromptsSpiritWhenTimePasses"/>; its menu
/// is <see cref="MenuKind.TimePasses"/>) and is done when it has none left; the silent reset of Time Passes then runs once, in the commit
/// of the last spirit to finish, just before the game moves to the next round's Growth.
///
/// With one spirit the game gives the same experience as <see cref="SoloGame"/>: there is nobody to wait for, so the Invader phase and
/// Time Passes run by themselves inside <see cref="AdvanceAsync"/>/<see cref="ChooseAsync"/> (their prompts are asked of the spirit
/// through its decision gateway, as in <see cref="SoloGame"/>) and the spirit only ever sees its Init, Growth, PlayCards, Fast and Slow
/// menus. The gates below are for two or more spirits.
///
/// The Invader phase is played one action at a time (<see cref="InvaderGates"/>): seat 0 starts each action (its menu is
/// <see cref="MenuKind.Invaders"/>, <see cref="NextInvaderAction"/> says what it is) and every other spirit waits. A Fear card is one action
/// and asks each spirit its own part; a land's Ravage, Build or Explore is one action and asks the spirit of that land's board. Each action
/// is resolved before the next starts.
/// </remarks>
public class MultiplayerGame {

	/// <summary> Passed to <see cref="ChooseAsync"/> to end a Fast or Slow step for the spirit without resolving anything. </summary>
	public const int Done = SoloGame.Done;

	public MultiplayerGame( GameState gameState ) {
		GameState = gameState;
		Lockstep = new Lockstep( gameState.Spirits.Length );
		Lockstep.StepChanged += OnStepChanged;
		Lockstep.SpiritDone += seat => SpiritDone?.Invoke( seat );
		_growth = new GrowthStage[gameState.Spirits.Length];
		GameState.Phase = Phase.Init;
	}

	public GameState GameState { get; }

	/// <summary> True when there is one spirit: nobody to wait for, so the Invader phase and Time Passes run by themselves, as in a solo game. </summary>
	public bool SingleSpirit => Spirits.Length == 1;

	public Spirit[] Spirits => GameState.Spirits;

	/// <summary> The sync rule: which step the game is in and which spirits are done with it. </summary>
	public Lockstep Lockstep { get; }

	public SyncStep Step => Lockstep.Step;

	/// <summary>
	/// The game-wide checkpoint version. It goes up by one for every committed action: a spirit's choice, and a spirit being marked done
	/// with a step (including when it has nothing to do). A rejected action does not change it.
	/// </summary>
	public int Version { get; private set; }

	/// <summary> The result once the game is over, for every spirit. </summary>
	public GameOverLogEntry? Result => _gameOver;

	/// <summary> During the Invader phase, the action seat 0 will run next (the last one <see cref="AdvanceAsync"/> found); otherwise null. </summary>
	public InvaderAction? NextInvaderAction { get; private set; }

	/// <summary> Raised after the game moves to a new step. </summary>
	public event Action<SyncStep>? StepChanged;

	/// <summary> Raised when a spirit finishes a step, before any step change that results. The seat is its index in <see cref="Spirits"/>. </summary>
	public event Action<int>? SpiritDone;

	/// <summary> Raised after an action is committed, with the seat that did it and the new <see cref="Version"/>. </summary>
	public event Action<int, int>? ActionCommitted;

	/// <summary> Raised with a seat whose <see cref="QuestionsFor"/> or waiting menu changed because of an action that spans spirits. </summary>
	public event Action<int>? QuestionsChanged;

	/// <summary> Raised when an action that spans spirits is dropped because a pick no longer fits (its owner starts it over): the owner's seat and why. </summary>
	public event Action<int, string>? ActionDropped;

	/// <summary>
	/// How long any spirit may take to answer one prompt. When one is not answered in time, the commit it belongs to is undone (the game is
	/// loaded from just before it) and the call returns a <see cref="MenuKind.Suspended"/> menu carrying that save; the spirit asks again to
	/// start the action over. Null (the default) waits forever.
	/// </summary>
	public TimeSpan? PromptTimeout {
		get => Spirits[0].PromptTimeout;
		set {
			foreach( Spirit spirit in Spirits )
				spirit.PromptTimeout = value;
		}
	}

	#region Save / Load

	/// <summary>
	/// The whole game as of now: the GameState plus the multiplayer state (version, step and done flags, each spirit's place in Growth, the
	/// Invader phase's place), so it can be written to disk and later passed to <see cref="Load"/> on a freshly built game. Only valid at an
	/// action boundary (not while a call is in progress). Call it from an execution context where <see cref="ActionScope"/> is initialized.
	/// A game that is over is not saved as over.
	/// </summary>
	public JsonObject Save() {
		JsonObject snapshot = GameState.ToJson( new GameStateSerializationContext( GameState ) );
		snapshot["Multiplayer"] = new JsonObject {
			["Version"] = Version,
			["Lockstep"] = Lockstep.ToJson(),
			["Growth"] = new JsonArray( _growth.Select( g => (JsonNode)(int)g ).ToArray() ),
			["Invader"] = _invader?.ToJson(),
			["Pending"] = new JsonArray( _pending.Select( p => (JsonNode)p.ToJson() ).ToArray() ),
			["NextPendingId"] = _nextPendingId,
		};
		return snapshot;
	}

	/// <summary>
	/// Restores a <see cref="Save"/> onto this game. Precondition: this game was built the same way as the one that was saved (see
	/// GameState.RestoreFromJson), and <see cref="ActionScope"/> is initialized on the calling context. Raises no events.
	/// </summary>
	public void Load( JsonObject snapshot ) {
		JsonObject multiplayer = snapshot["Multiplayer"]!.AsObject();
		int savedSpirits = ( (JsonArray)( (JsonArray)multiplayer["Lockstep"]! )[1]! ).Count;
		if( savedSpirits != Spirits.Length )
			throw new InvalidOperationException( $"The save has {savedSpirits} spirits but this game has {Spirits.Length}." );
		GameState.RestoreFromJson( snapshot, new GameStateSerializationContext( GameState ) );
		Version = multiplayer["Version"]!.GetValue<int>();
		Lockstep.RestoreFromJson( (JsonArray)multiplayer["Lockstep"]! );
		var growth = (JsonArray)multiplayer["Growth"]!;
		for( int i = 0; i < _growth.Length; ++i )
			_growth[i] = (GrowthStage)growth[i]!.GetValue<int>();
		if( multiplayer["Invader"] is JsonArray invader ) {
			_invader = new InvaderGates( GameState );
			_invader.RestoreFromJson( invader );
		} else
			_invader = null;
		NextInvaderAction = null;
		_gameOver = null;
		_pending.Clear();
		if( multiplayer["Pending"] is JsonArray pending )
			_pending.AddRange( pending.Select( p => PendingAction.FromJson( p!.AsObject() ) ) );
		_nextPendingId = multiplayer["NextPendingId"]?.GetValue<int>() ?? 1;
	}

	#endregion Save / Load

	#region Actions that span spirits

	/// <summary> How long a spirit may leave a question about another spirit's action unanswered before that spirit's owner may answer for it. </summary>
	public TimeSpan PendingTimeout { get; set; } = TimeSpan.FromMinutes( 2 );

	/// <summary> The time, for <see cref="PendingTimeout"/>. A test can set it. </summary>
	public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;

	/// <summary>
	/// The decisions of other spirits' actions that this spirit can answer now: those that wait for it, and those of its own actions that wait
	/// for a spirit that has taken longer than <see cref="PendingTimeout"/> (it may pick for that spirit). Not a menu: the spirit may carry on with
	/// its own menu first.
	/// </summary>
	public PendingQuestion[] QuestionsFor( Spirit spirit ) {
		int seat = SeatOf( spirit );
		DateTimeOffset now = Clock();
		return [.. _pending
			.Where( p => p.AskedSeat is int asked && ( asked == seat || p.OwnerSeat == seat && IsLate( p, now ) ) )
			.Select( p => new PendingQuestion( p.Id, p.OwnerSeat, p.AskedSeat!.Value, p.ActionTitle, p.Prompt, p.Options, p.OwnerSeat == seat && p.AskedSeat != seat ) )];
	}

	/// <summary>
	/// Answers a question from <see cref="QuestionsFor"/> with the position of one of its options, then runs the action again with the new pick:
	/// it is committed if it is finished, or it asks the next question. Returns the answering spirit's own menu, as <see cref="AdvanceAsync"/> does.
	/// </summary>
	public Task<PendingMenu> AnswerAsync( Spirit spirit, int questionId, int option ) {
		int seat = SeatOf( spirit );
		return Commit( () => AnswerCore( seat, questionId, option ) );
	}

	async Task<PendingMenu> AnswerCore( int seat, int questionId, int option ) {
		PendingAction action = _pending.FirstOrDefault( p => p.Id == questionId && p.AskedSeat is not null )
			?? throw new InvalidOperationException( $"There is no question {questionId} waiting for an answer." );
		if( seat != action.AskedSeat && !( seat == action.OwnerSeat && IsLate( action, Clock() ) ) )
			throw new InvalidOperationException( $"Seat {seat} cannot answer question {questionId}: it is for seat {action.AskedSeat}." );
		if( (uint)option >= (uint)action.Options.Length )
			throw new ArgumentOutOfRangeException( nameof( option ) );
		try {
			action.Picks.Add( (action.AskedSeat!.Value, action.Options[option]) );
			action.ClearQuestion();
			if( await RunPendingAsync( action, interactive: false ) )
				Committed( action.OwnerSeat );
		}
		catch( GameOverException gameOver ) {
			return GameOver( gameOver );
		}
		return await AdvanceCore( seat );
	}

	bool IsLate( PendingAction action, DateTimeOffset now ) => PendingTimeout <= now - action.AskedAt;

	/// <summary> Starts a Fast or Slow action. False when it did not finish: it is waiting for another spirit, or it started over. </summary>
	async Task<bool> RunActionAsync( int seat, Phase phase, int index, IOption? target ) {
		Spirit spirit = Spirits[seat];
		IActionFactory factory = spirit.GetActionMenu( phase )[index];
		if( SingleSpirit ) { // nobody else to ask
			await spirit.ResolveActionAsync( factory, phase, target );
			return true;
		}
		var action = new PendingAction { Id = _nextPendingId++, OwnerSeat = seat, Phase = phase, ActionTitle = factory.Title, TargetText = target?.Text };
		return await RunPendingAsync( action, interactive: true );
	}

	/// <summary> Starts the next action of the Invader phase. False when it did not finish: it is waiting for another spirit, or it started over. </summary>
	async Task<bool> RunInvaderActionAsync( int seat ) {
		string label = NextInvaderAction?.Label ?? _invader!.Peek()?.Label ?? throw new InvalidOperationException( "The Invader phase is finished." );
		var action = new PendingAction { Id = _nextPendingId++, OwnerSeat = seat, Phase = Phase.Invaders, ActionTitle = label, IsInvader = true };
		return await RunPendingAsync( action, interactive: true );
	}

	/// <summary>
	/// Runs the action from its start with its picks. Finished: true (the caller commits it). Stopped at a decision with no pick: the game is
	/// put back as it was, the action keeps its picks and asks that spirit. A pick that does not fit: the game is put back and the action is
	/// dropped, so its owner starts it over.
	/// </summary>
	async Task<bool> RunPendingAsync( PendingAction action, bool interactive ) {
		if( !_pending.Contains( action ) )
			_pending.Add( action );
		JsonObject checkpoint = Save();
		var cursor = new PickCursor();
		for( int seat = 0; seat < Spirits.Length; ++seat )
			Spirits[seat].PickSource = new ActionPicks( action, interactive, seat, cursor );
		try {
			if( action.IsInvader ) {
				if( _invader?.Peek()?.Label != action.ActionTitle )
					throw new PickMismatchException( $"{action.ActionTitle} is not the next Invader action any more." );
				await _invader.RunNextAsync();
				NextInvaderAction = null;
			}
			else {
				Spirit owner = Spirits[action.OwnerSeat];
				IActionFactory factory = owner.GetActionMenu( action.Phase ).FirstOrDefault( f => f.Title == action.ActionTitle )
					?? throw new PickMismatchException( $"{action.ActionTitle} is not available any more." );
				IOption? target = action.TargetText is null ? null
					: FindTarget( action.TargetText ) ?? throw new PickMismatchException( $"{action.TargetText} is not there any more." );
				await owner.ResolveActionAsync( factory, action.Phase, target );
			}
		}
		catch( NeedsPickException thrown ) {
			NeedsPickException needs = cursor.Needs ?? thrown; // (the first one: others can come from hooks that run while the action unwinds)
			PendingAction asked = RollBack( checkpoint, action );
			asked.AskedSeat = needs.Seat;
			asked.Prompt = needs.Decision.Prompt;
			asked.Options = [.. needs.Decision.Options.Select( o => o.Text )];
			asked.AskedAt = Clock();
			if( Lockstep.Step != SyncStep.Invaders && Lockstep.IsDone( needs.Seat ) ) { // it has to answer before the step can end
				Lockstep.Reopen( needs.Seat );
				if( !asked.Reopened.Contains( needs.Seat ) ) asked.Reopened.Add( needs.Seat );
			}
			QuestionsChanged?.Invoke( needs.Seat );
			QuestionsChanged?.Invoke( action.OwnerSeat );
			return false;
		}
		catch( PickMismatchException mismatch ) {
			PendingAction dropped = RollBack( checkpoint, action );
			_pending.Remove( dropped );
			await ReopenedSeatsAreDoneAgain( dropped );
			ActionDropped?.Invoke( action.OwnerSeat, mismatch.Message );
			QuestionsChanged?.Invoke( action.OwnerSeat );
			return false;
		}
		catch( GameOverException ) {
			throw;
		}
		catch {
			RollBack( checkpoint, action );
			throw;
		}
		finally {
			foreach( Spirit spirit in Spirits )
				spirit.PickSource = null;
		}
		_pending.Remove( action );
		await ReopenedSeatsAreDoneAgain( action );
		QuestionsChanged?.Invoke( action.OwnerSeat );
		return true;
	}

	/// <summary> A spirit or a land, by its text. </summary>
	IOption? FindTarget( string text )
		=> (IOption?)Spirits.FirstOrDefault( s => ( (IOption)s ).Text == text ) ?? ActionScope.Current.Spaces.FirstOrDefault( s => ( (IOption)s ).Text == text );

	/// <summary> Loads the game from the checkpoint and finds the action in it again (a new object), with the picks it has now. </summary>
	PendingAction RollBack( JsonObject checkpoint, PendingAction action ) {
		Load( checkpoint );
		PendingAction restored = _pending.First( p => p.Id == action.Id );
		restored.Picks.Clear();
		restored.Picks.AddRange( action.Picks );
		restored.Reopened.Clear();
		restored.Reopened.AddRange( action.Reopened );
		return restored;
	}

	/// <summary> The spirits that were done and were reopened to answer this action are done again, unless another action still waits for them. </summary>
	async Task ReopenedSeatsAreDoneAgain( PendingAction action ) {
		foreach( int seat in action.Reopened )
			if( !Lockstep.IsDone( seat ) && !_pending.Any( p => p != action && p.AskedSeat == seat ) )
				await FinishStepAsync( seat );
	}

	#endregion Actions that span spirits

	#region Stepwise core

	/// <summary>
	/// Runs what needs nothing from the spirit (marking it done when it has nothing left to do in the step, running the end of its
	/// growth) until it has a choice, and returns what it can pick from. When the spirit is done with the step it returns a Waiting
	/// menu. Safe to call repeatedly: when the spirit is already waiting on a menu it changes nothing and returns it.
	/// </summary>
	public Task<PendingMenu> AdvanceAsync( Spirit spirit ) {
		int seat = SeatOf( spirit );
		return Commit( () => AdvanceCore( seat ) );
	}

	/// <summary>
	/// Resolves the spirit's pick from the menu <see cref="AdvanceAsync"/> last gave it, then advances to its next menu. Only one
	/// action is committed at a time: another spirit's call waits until this one has finished. An action's own sub-decisions are asked
	/// of the spirit through its decision gateway, as in <see cref="SoloGame"/>.
	/// </summary>
	/// <param name="index">The position in <see cref="PendingMenu.Options"/>, or <see cref="Done"/> to end a Fast or Slow step.</param>
	/// <param name="target">For a Fast or Slow action picked together with its target (<see cref="Spirit.CombineActionsAndTargets"/>).</param>
	public Task<PendingMenu> ChooseAsync( Spirit spirit, int index, IOption? target = null ) {
		int seat = SeatOf( spirit );
		return Commit( () => ChooseCore( seat, index, target ) );
	}

	async Task<PendingMenu> AdvanceCore( int seat ) {
		try {
			while( true ) {
				if( _gameOver is not null ) return GameOverMenu();
				if( _pending.FirstOrDefault( p => p.OwnerSeat == seat ) is PendingAction mine ) // its action is waiting for another spirit
					return new PendingMenu( MenuKind.Waiting, [], WaitingOn: mine.AskedSeat is int asked ? [asked] : Lockstep.WaitingOn );
				if( Lockstep.IsDone( seat ) ) return Waiting();

				Spirit spirit = Spirits[seat];
				switch( Lockstep.Step ) {

					case SyncStep.Invaders:
						// Seat 0 starts every action of the phase; the others wait for it.
						if( seat != Lockstep.InvaderSeat ) return Waiting();
						if( SingleSpirit ) {
							// Nobody to wait for: run the whole phase now, as SoloGame does.
							while( _invader!.Peek() is not null ) {
								await _invader.RunNextAsync();
								Committed( seat );
								if( _commitCheckpoint is not null )
									_commitCheckpoint = Save(); // a timeout in a later action keeps the answers to this one
							}
							NextInvaderAction = null;
							Lockstep.FinishInvaders();
							Committed( seat );
							break;
						}
						NextInvaderAction = _invader!.Peek();
						if( NextInvaderAction is not null ) return new PendingMenu( MenuKind.Invaders, [] );
						Lockstep.FinishInvaders(); // the phase is over: on to Slow
						Committed( seat );
						break;

					case SyncStep.Init:
						IActionFactory[] initMenu = spirit.GetActionMenu( Phase.Init );
						if( 0 < initMenu.Length ) return new PendingMenu( MenuKind.Init, initMenu );
						await MarkDoneAsync( seat );
						break;

					case SyncStep.Growth:
						if( _growth[seat] == GrowthStage.Actions ) {
							if( spirit.HasMoreGrowthActions )
								return new PendingMenu( MenuKind.Growth, spirit.GetGrowthMenu() );
							await spirit.EndGrowth();
							_growth[seat] = GrowthStage.PlayCards;
							Committed( seat );
						}
						// Picking all the cards is one grouped action, so it has no option list of its own.
						return new PendingMenu( MenuKind.PlayCards, [] );

					case SyncStep.Fast:
						IActionFactory[] fastMenu = spirit.GetActionMenu( Phase.Fast );
						if( 0 < fastMenu.Length ) return new PendingMenu( MenuKind.Fast, fastMenu );
						await MarkDoneAsync( seat );
						break;

					case SyncStep.Slow:
						IActionFactory[] slowMenu = spirit.GetActionMenu( Phase.Slow );
						if( 0 < slowMenu.Length ) return new PendingMenu( MenuKind.Slow, slowMenu );
						await MarkDoneAsync( seat );
						break;

					case SyncStep.TimePasses:
						// With one spirit the reset asks the spirit itself (Reclaim 1 instead of discard runs inside it, as in SoloGame).
						if( !SingleSpirit && 0 < GameState.TimePassesPromptsFor( spirit ).Length )
							return new PendingMenu( MenuKind.TimePasses, [] );
						await MarkDoneAsync( seat );
						break;

					default:
						throw new InvalidOperationException( $"Unhandled step {Lockstep.Step}" );
				}
			}
		}
		catch( GameOverException gameOver ) {
			return GameOver( gameOver );
		}
	}

	async Task<PendingMenu> ChooseCore( int seat, int index, IOption? target ) {
		if( _gameOver is not null ) return GameOverMenu();
		if( !Lockstep.CanAct( seat ) )
			throw new InvalidOperationException( $"Seat {seat} has nothing to choose: it is done with {Lockstep.Step}." );

		Spirit spirit = Spirits[seat];
		bool markedDone = false;
		try {
			switch( Lockstep.Step ) {

				case SyncStep.Init:
					await spirit.ResolveActionAsync( spirit.GetActionMenu( Phase.Init )[index], Phase.Init );
					break;

				case SyncStep.Growth:
					if( _growth[seat] == GrowthStage.Actions )
						await spirit.ResolveGrowthActionAsync( spirit.GetGrowthMenu()[index] );
					else {
						await spirit.SelectAndPlayCardsFromHand();
						markedDone = true;
					}
					break;

				case SyncStep.Fast:
					if( index == Done ) markedDone = true;
					else if( !await RunActionAsync( seat, Phase.Fast, index, target ) ) return await AdvanceCore( seat );
					break;

				case SyncStep.Slow:
					if( index == Done ) markedDone = true;
					else if( !await RunActionAsync( seat, Phase.Slow, index, target ) ) return await AdvanceCore( seat );
					break;

				case SyncStep.Invaders:
					// Resolves the next action. Seat 0 (the one that starts it) is asked as always; a decision of any other spirit stops it, and
					// that spirit is asked on its side channel (see the actions that span spirits).
					if( !await RunInvaderActionAsync( seat ) ) return await AdvanceCore( seat );
					break;

				case SyncStep.TimePasses:
					// The spirit answers its next time-passes prompt (Reclaim 1 instead of discard).
					await GameState.RunTimePassesPromptAsync( GameState.TimePassesPromptsFor( spirit )[0] );
					break;

				default:
					throw new InvalidOperationException( $"Unhandled step {Lockstep.Step}" );
			}

			// One commit for the choice. Marking the spirit done is part of the same commit and may cross the barrier.
			Committed( seat );
			if( markedDone )
				await FinishStepAsync( seat );
		}
		catch( GameOverException gameOver ) {
			return GameOver( gameOver );
		}
		return await AdvanceCore( seat );
	}

	async Task MarkDoneAsync( int seat ) {
		await FinishStepAsync( seat );
		Committed( seat );
	}

	/// <summary>
	/// Marks the seat done with the step. The last spirit to finish TimePasses also runs the silent reset of Time Passes, first, so the new
	/// round starts from the reset game.
	/// </summary>
	async Task FinishStepAsync( int seat ) {
		if( Lockstep.Step == SyncStep.TimePasses && Lockstep.WaitingOn is [var last] && last == seat ) {
			// Every prompting action was answered in this step. One added after its spirit finished it would be run by the reset, which
			// would ask a spirit that is no longer answering.
			if( !SingleSpirit && Spirits.Any( s => 0 < GameState.TimePassesPromptsFor( s ).Length ) )
				throw new InvalidOperationException( "A time-passes prompt was added after its spirit finished the TimePasses step." );
			await GameState.TriggerTimePasses();
		}
		Lockstep.MarkDone( seat );
	}

	void Committed( int seat ) {
		++Version;
		ActionCommitted?.Invoke( seat, Version );
	}

	PendingMenu Waiting() => new( MenuKind.Waiting, [], WaitingOn: Lockstep.WaitingOn );

	PendingMenu GameOverMenu() => new( MenuKind.GameOver, [] );

	/// <summary> A game-over from any spirit's commit ends the game for everyone. </summary>
	PendingMenu GameOver( GameOverException gameOver ) {
		if( _gameOver is null ) {
			_gameOver = gameOver.Status;
			GameState.Result = gameOver.Status;
			GameState.Log( gameOver.Status );
		}
		return GameOverMenu();
	}

	#endregion Stepwise core

	#region Steps

	void OnStepChanged( SyncStep step ) {
		switch( step ) {
			case SyncStep.Growth:
				GameState.Log( new Log.Round( GameState.RoundNumber ) );
				SetPhase( Phase.Growth );
				foreach( Spirit spirit in Spirits )
					spirit.GrowthTrack.Reset();
				Array.Fill( _growth, GrowthStage.Actions );
				break;
			case SyncStep.Fast:
				SetPhase( Phase.Fast );
				break;
			case SyncStep.Invaders:
				SetPhase( Phase.Invaders );
				_invader = new InvaderGates( GameState );
				NextInvaderAction = null;
				break;
			case SyncStep.Slow:
				SetPhase( Phase.Slow );
				break;
		}
		StepChanged?.Invoke( step );
	}

	void SetPhase( Phase phase ) {
		GameState.Phase = phase;
		GameState.Log( new Log.Phase( phase ) );
	}

	#endregion Steps

	#region Commit lock

	/// <summary>
	/// Runs the work as the only commit in progress, on its own execution context (<see cref="ActionScope"/> is an AsyncLocal and
	/// GameState is not thread safe, so nothing else may touch the game while an action is being applied).
	/// </summary>
	async Task<PendingMenu> Commit( Func<Task<PendingMenu>> work ) {
		await _lock.WaitAsync();
		try {
			return await Task.Run( async () => {
				ActionScope.Initialize( GameState.RootScope );
				// With a prompt timeout set, remember the game as it is: a prompt that times out undoes what this commit did so far.
				_commitCheckpoint = Spirits.Any( s => s.PromptTimeout is not null ) ? Save() : null;
				try {
					return await work();
				}
				catch( PromptTimeoutException ) when( _commitCheckpoint is not null ) {
					JsonObject checkpoint = _commitCheckpoint;
					Load( checkpoint );
					return new PendingMenu( MenuKind.Suspended, [], checkpoint );
				}
				finally {
					_commitCheckpoint = null;
				}
			} );
		}
		finally {
			_lock.Release();
		}
	}

	/// <summary> The game as of the start of the commit in progress (or after its last Invader action); null when no prompt timeout is set. </summary>
	JsonObject? _commitCheckpoint;

	#endregion Commit lock

	int SeatOf( Spirit spirit ) {
		int seat = Array.IndexOf( Spirits, spirit );
		return 0 <= seat ? seat : throw new ArgumentException( $"{spirit.SpiritName} is not one of this game's spirits.", nameof( spirit ) );
	}

	/// <summary> Where a spirit is within the Growth step: its growth actions, then playing cards. </summary>
	enum GrowthStage { Actions, PlayCards }

	readonly SemaphoreSlim _lock = new( 1, 1 );
	readonly GrowthStage[] _growth;
	readonly List<PendingAction> _pending = [];
	int _nextPendingId = 1;
	InvaderGates? _invader;
	GameOverLogEntry? _gameOver;
}
