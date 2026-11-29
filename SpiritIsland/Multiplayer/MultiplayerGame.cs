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
		GameState.NewLogEntry += OnLogEntry;
	}

	/// <summary> What the commit in progress has logged so far (kept with the commit when it is made, see <see cref="CommittedSince"/>). </summary>
	void OnLogEntry( SpiritIsland.Log.ILogEntry entry ) {
		try {
			string text = entry.Msg( SpiritIsland.Log.LogLevel.Info );
			if( !string.IsNullOrEmpty( text ) ) _runLog.Add( text );
			_runEntries.Add( entry );
		}
		catch( Exception ) { /* a log entry that cannot be written is not worth stopping the game for */ }
	}

	readonly List<string> _runLog = [];
	readonly List<SpiritIsland.Log.ILogEntry> _runEntries = [];
	readonly List<CommittedAction> _commits = [];

	/// <summary>
	/// What was committed after the given version, oldest first: the spirit that did it and what it logged. A client whose picks were rejected
	/// shows this to say what changed. Kept in memory only: it starts empty again when a game is loaded.
	/// </summary>
	public CommittedAction[] CommittedSince( int version ) => [.. _commits.Where( c => version < c.Version )];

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

	/// <summary>
	/// For a server that only builds actions from picks and keeps no person waiting: a decision that is asked of a spirit outside of such an action
	/// (when its Growth ends, say) would wait for ever, so it throws a <see cref="LivePromptException"/> instead.
	/// </summary>
	public bool RefuseLivePrompts {
		get => _refuseLivePrompts;
		set {
			_refuseLivePrompts = value;
			foreach( Spirit spirit in Spirits ) spirit.PickSource = value ? new RefusePicks( spirit.SpiritName ) : null;
		}
	}
	bool _refuseLivePrompts;

	/// <summary>
	/// Raised while <see cref="StepAsync"/> is stopped at the decision that needs the next pick, before the action is undone: the game is then as the
	/// picks so far have left it (a card played is in play, a token moved is where it went), so a client can show the action as it goes.
	/// </summary>
	public event Action? StepReachedADecision;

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

	/// <summary> The action of this spirit that is waiting for another spirit, if there is one, and when the spirit may answer for the other one. </summary>
	public WaitingAction? WaitingActionOf( Spirit spirit ) {
		int seat = SeatOf( spirit );
		return _pending.FirstOrDefault( p => p.OwnerSeat == seat && p.AskedSeat is not null ) is { } p
			? new WaitingAction( p.AskedSeat!.Value, p.ActionTitle, p.Prompt, p.AskedAt, p.AskedAt + PendingTimeout ) : null;
	}

	/// <summary> The next action of the Invader phase that seat 0 will run, while the phase is on (everybody may be told what it is); otherwise null. </summary>
	public string? UpcomingInvaderAction {
		get {
			if( _gameOver is not null || Lockstep.Step != SyncStep.Invaders ) return null;
			try { return NextInvaderAction?.Label ?? _invader?.Peek()?.Label; }
			catch( GameOverException ) { return null; } // (looking ahead in a game that has just been lost is not an error)
		}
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
				Committed( action.OwnerSeat, action.ActionTitle );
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
		var action = new PendingAction { Id = _nextPendingId++, OwnerSeat = seat, Phase = Phase.Invaders, ActionTitle = label, Kind = ActionKind.Invader };
		return await RunPendingAsync( action, interactive: true );
	}

	/// <summary>
	/// Runs the action from its start with its picks. Finished: true (the caller commits it). Stopped at a decision with no pick: the game is
	/// put back as it was, the action keeps its picks and asks that spirit. A pick that does not fit: the game is put back and the action is
	/// dropped, so its owner starts it over.
	/// </summary>
	async Task<bool> RunPendingAsync( PendingAction action, bool interactive )
		=> ( await RunPendingCoreAsync( action, interactive, scripted: false, dryRun: false ) ).Outcome == RunOutcome.Finished;

	enum RunOutcome { Finished, Asked, Dropped }

	record PendingRun( RunOutcome Outcome, NeedsPickException? Needs = null, PickMismatchException? Mismatch = null );

	/// <param name="interactive">The spirit that plays the action is asked as usual (not from the picks) once the picks run out.</param>
	/// <param name="scripted">A client built the picks for the whole of the action (<see cref="StepAsync"/>, <see cref="SubmitAsync"/>): a decision of the
	/// player's own with no pick left is not kept as a question, and a pick that does not fit is reported to the caller, not as a dropped action.</param>
	/// <param name="dryRun">Nothing stays: even a finished action is undone, and nothing is raised or kept.</param>
	async Task<PendingRun> RunPendingCoreAsync( PendingAction action, bool interactive, bool scripted, bool dryRun ) {
		if( !_pending.Contains( action ) )
			_pending.Add( action );
		JsonObject checkpoint = Save();
		var cursor = new PickCursor();
		for( int seat = 0; seat < Spirits.Length; ++seat )
			Spirits[seat].PickSource = new ActionPicks( action, interactive, seat, cursor );
		try {
			Spirit owner = Spirits[action.OwnerSeat];
			switch( action.Kind ) {
				case ActionKind.Invader:
					if( _invader?.Peek()?.Label != action.ActionTitle )
						throw new PickMismatchException( $"{action.ActionTitle} is not the next Invader action any more." );
					await _invader.RunNextAsync();
					NextInvaderAction = null;
					break;
				case ActionKind.Init:
					await owner.ResolveActionAsync( FindInMenu( owner.GetActionMenu( Phase.Init ), action ), Phase.Init );
					break;
				case ActionKind.Growth:
					await owner.ResolveGrowthActionAsync( FindInMenu( owner.GetGrowthMenu(), action ) );
					break;
				case ActionKind.PlayCards:
					await owner.SelectAndPlayCardsFromHand();
					break;
				case ActionKind.EndGrowth:
					await owner.EndGrowth();
					break;
				case ActionKind.TimePasses:
					if( GameState.TimePassesPromptsFor( owner ).Length == 0 )
						throw new PickMismatchException( "There is no time-passes prompt for this spirit any more." );
					await GameState.RunTimePassesPromptAsync( GameState.TimePassesPromptsFor( owner )[0] );
					break;
				default:
					IActionFactory factory = FindInMenu( owner.GetActionMenu( action.Phase ), action );
					IOption? target = action.TargetText is null ? null
						: FindTarget( action.TargetText ) ?? throw new PickMismatchException( $"{action.TargetText} is not there any more." );
					await owner.ResolveActionAsync( factory, action.Phase, target );
					break;
			}
			if( cursor.Position < action.Picks.Count ) // the action finished without asking for all of them
				throw new PickMismatchException( $"Pick {cursor.Position} was not asked for: the action is finished." ) { PickIndex = cursor.Position };
		}
		catch( NeedsPickException thrown ) {
			NeedsPickException needs = cursor.Needs ?? thrown; // (the first one: others can come from hooks that run while the action unwinds)
			if( dryRun ) StepReachedADecision?.Invoke(); // (the game as the picks so far left it, before it is undone)
			PendingAction asked = RollBack( checkpoint, action );
			if( dryRun || scripted && needs.Seat == action.OwnerSeat ) { // the player's own picks ran out: nothing is kept
				_pending.Remove( asked );
				return new PendingRun( RunOutcome.Asked, Needs: needs );
			}
			asked.AskedSeat = needs.Seat;
			asked.Prompt = needs.Decision.Prompt;
			asked.Options = PickIds.Of( needs.Decision.Options );
			asked.AskedAt = Clock();
			if( Lockstep.Step != SyncStep.Invaders && Lockstep.IsDone( needs.Seat ) ) { // it has to answer before the step can end
				Lockstep.Reopen( needs.Seat );
				if( !asked.Reopened.Contains( needs.Seat ) ) asked.Reopened.Add( needs.Seat );
			}
			QuestionsChanged?.Invoke( needs.Seat );
			QuestionsChanged?.Invoke( action.OwnerSeat );
			return new PendingRun( RunOutcome.Asked, Needs: needs );
		}
		catch( PickMismatchException mismatch ) {
			PendingAction dropped = RollBack( checkpoint, action );
			_pending.Remove( dropped );
			if( !scripted && !dryRun ) { // (a client that built the picks is told by the result, not by an event)
				await ReopenedSeatsAreDoneAgain( dropped );
				ActionDropped?.Invoke( action.OwnerSeat, mismatch.Message );
				QuestionsChanged?.Invoke( action.OwnerSeat );
			}
			return new PendingRun( RunOutcome.Dropped, Mismatch: mismatch );
		}
		catch( GameOverException ) {
			if( dryRun ) _pending.Remove( RollBack( checkpoint, action ) ); // (an action that was only being looked at must not stay behind as a waiting one)
			throw;
		}
		catch {
			_pending.Remove( RollBack( checkpoint, action ) );
			throw;
		}
		finally {
			foreach( Spirit spirit in Spirits )
				spirit.PickSource = _refuseLivePrompts ? new RefusePicks( spirit.SpiritName ) : null;
		}
		if( dryRun ) {
			_pending.Remove( RollBack( checkpoint, action ) );
			return new PendingRun( RunOutcome.Finished );
		}
		_pending.Remove( action );
		await ReopenedSeatsAreDoneAgain( action );
		QuestionsChanged?.Invoke( action.OwnerSeat );
		return new PendingRun( RunOutcome.Finished );
	}

	/// <summary> The action in the menu by its title; the action starts over when it is not there any more. </summary>
	static IActionFactory FindInMenu( IActionFactory[] menu, PendingAction action )
		=> FindByTitle( menu, action.ActionTitle ) ?? throw new PickMismatchException( $"{action.ActionTitle} is not available any more." );

	/// <summary>
	/// The titles a client uses to name the actions of a menu. Two actions can have the same title (River Surges' growth has two "Place Presence(1)"
	/// in different groups): the second is "Place Presence(1) [2]", and so on, as the solo web client names repeated options.
	/// </summary>
	public static string[] MenuTitles( IEnumerable<IActionFactory> menu ) {
		var seen = new Dictionary<string, int>();
		return [.. menu.Select( f => {
			int n = seen[f.Title] = seen.GetValueOrDefault( f.Title ) + 1;
			return n == 1 ? f.Title : $"{f.Title} [{n}]";
		} )];
	}

	/// <summary> The action of the menu with that title (see <see cref="MenuTitles"/>); null if there is none. </summary>
	static IActionFactory? FindByTitle( IActionFactory[] menu, string title ) {
		int index = Array.IndexOf( MenuTitles( menu ), title );
		return index < 0 ? null : menu[index];
	}

	#region Stepping and submitting an action built from picks

	/// <summary> The "action" to pass for playing the cards of the Growth step (it is one grouped action and has no title). </summary>
	public const string PlayCardsAction = "Play cards";

	/// <summary>
	/// The choices of the spirit's menu with what each action could target (a Fast or Slow power: the lands or spirits it could hit; a Growth action:
	/// the spirit itself), as <see cref="TargetedAction"/>s, so a client can offer an action together with its target (drag a power onto a land). An action
	/// that cannot say what it targets stays as it is. A choice is made with <see cref="StepAsync"/> or <see cref="SubmitAsync"/> by giving the action's
	/// title and the target's text as <c>target</c>. Nothing is applied.
	/// </summary>
	public Task<IOption[]> CombinedMenuAsync( Spirit spirit, PendingMenu menu )
		=> RunLocked<IOption[]>( async () => menu.Kind is MenuKind.Fast or MenuKind.Slow or MenuKind.Growth
			? await spirit.GetCombinedActionMenu( menu.Options ) : [.. menu.Options] );

	/// <summary> The "action" to pass to <see cref="SubmitAsync"/> for ending the Fast or Slow step without doing anything else. </summary>
	public const string DoneAction = "Done";

	/// <summary> The "action" to pass for answering a spirit's next time-passes prompt (its menu is <see cref="MenuKind.TimePasses"/>). </summary>
	public const string TimePassesAction = "Time passes";

	/// <summary>
	/// The "action" to pass for ending a spirit's Growth when ending it asks the spirit something (its menu is <see cref="MenuKind.EndGrowth"/>). Only when
	/// <see cref="RefuseLivePrompts"/> is set: otherwise the spirit is asked as it goes, as in <see cref="SoloGame"/>.
	/// </summary>
	public const string EndGrowthAction = "End growth";

	/// <summary>
	/// Finds out what an action built from picks needs next, without applying anything. <paramref name="action"/> is the title of an option of
	/// the spirit's menu (or <see cref="PlayCardsAction"/>) and <paramref name="picks"/> are the texts of the options it picked, in order, for the
	/// decisions of its own that the action asked. The action is run from its start on the newest state and then undone. The answer says that the
	/// picks complete the action, or the next decision that needs a pick (the spirit's own, or another spirit's: the action then waits for that
	/// spirit when it is submitted), or which pick does not fit. A client builds its picks one at a time by calling this.
	/// </summary>
	public Task<StepResult> StepAsync( Spirit spirit, string action, IReadOnlyList<string> picks, string? target = null ) {
		int seat = SeatOf( spirit );
		return RunLocked( async () => {
			PendingAction? built = BuildScripted( seat, action, picks, target, out string? error );
			if( built is null ) return new StepResult( StepOutcome.Invalid, Version, Why: error );
			try {
				PendingRun run = await RunPendingCoreAsync( built, interactive: false, scripted: true, dryRun: true );
				return run.Outcome switch {
					RunOutcome.Finished => new StepResult( StepOutcome.Complete, Version ),
					RunOutcome.Asked => new StepResult( StepOutcome.NeedsPick, Version, Next: ToNext( run.Needs! ) ),
					_ => new StepResult( StepOutcome.Invalid, Version, BadPick: run.Mismatch!.PickIndex, Why: run.Mismatch.Message ),
				};
			}
			catch( GameOverException ) {
				return new StepResult( StepOutcome.Complete, Version ); // (it would end the game: it is complete)
			}
		} );
	}

	/// <summary>
	/// Commits an action built from picks (see <see cref="StepAsync"/>) against the newest state. <paramref name="checkpointVersion"/> is the version
	/// the picks were built against: a newer game is fine (the picks are matched again by their text), and it only says which commits to report
	/// if the picks are rejected. Every pick fits and the action is finished: it is committed (<see cref="SubmitOutcome.Accepted"/>). It reaches a
	/// decision of another spirit: it waits for that spirit, with its picks kept (<see cref="SubmitOutcome.WaitingForAnotherSpirit"/>). The picks
	/// run out at a decision of the spirit's own: nothing is applied (<see cref="SubmitOutcome.Incomplete"/>). A pick no longer fits: nothing is
	/// applied, and the result names the pick and what the other spirits committed since (<see cref="SubmitOutcome.Rejected"/>).
	/// </summary>
	public Task<SubmitResult> SubmitAsync( Spirit spirit, int checkpointVersion, string action, IReadOnlyList<string> picks, string? target = null ) {
		int seat = SeatOf( spirit );
		return RunLocked( () => SubmitCore( seat, checkpointVersion, action, picks, target ) );
	}

	async Task<SubmitResult> SubmitCore( int seat, int checkpointVersion, string title, IReadOnlyList<string> picks, string? target ) {
		SubmitResult Rejected( string why, int? badPick = null ) => new( SubmitOutcome.Rejected, Version, BadPick: badPick, Why: why, Since: CommittedSince( checkpointVersion ) );
		if( _gameOver is not null ) return Rejected( "The game is over." );
		if( !Lockstep.CanAct( seat ) ) return Rejected( $"Seat {seat} has nothing to do: it is done with {Lockstep.Step}." );
		if( _pending.Any( p => p.OwnerSeat == seat ) ) return Rejected( "An action of this spirit is already waiting for another spirit." );

		try {
			if( title == DoneAction && Lockstep.Step is SyncStep.Fast or SyncStep.Slow ) {
				Committed( seat, DoneAction );
				await FinishStepAsync( seat );
				return new SubmitResult( SubmitOutcome.Accepted, Version, Menu: await AdvanceCore( seat ) );
			}

			PendingAction? action = BuildScripted( seat, title, picks, target, out string? error );
			if( action is null ) return Rejected( error! );

			PendingRun run = await RunPendingCoreAsync( action, interactive: false, scripted: true, dryRun: false );
			switch( run.Outcome ) {
				case RunOutcome.Finished:
					Committed( seat, action.ActionTitle );
					if( action.Kind == ActionKind.EndGrowth )
						_growth[seat] = GrowthStage.PlayCards;
					if( action.Kind == ActionKind.PlayCards )
						await FinishStepAsync( seat ); // (playing the cards ends the spirit's Growth)
					return new SubmitResult( SubmitOutcome.Accepted, Version, Menu: await AdvanceCore( seat ) );
				case RunOutcome.Asked when run.Needs!.Seat == seat:
					return new SubmitResult( SubmitOutcome.Incomplete, Version, Next: ToNext( run.Needs ) );
				case RunOutcome.Asked:
					++_nextPendingId; // it is kept
					return new SubmitResult( SubmitOutcome.WaitingForAnotherSpirit, Version, Menu: await AdvanceCore( seat ), Next: ToNext( run.Needs! ) );
				default:
					return Rejected( run.Mismatch!.Message, run.Mismatch.PickIndex );
			}
		}
		catch( GameOverException gameOver ) {
			return new SubmitResult( SubmitOutcome.Accepted, Version, Menu: GameOver( gameOver ) );
		}
	}

	static NextDecision ToNext( NeedsPickException needs ) => new( needs.Seat, needs.Decision.Prompt, PickIds.Of( needs.Decision.Options ) ) { Decision = needs.Decision };

	/// <summary> The action for what the spirit can do now; null (with the reason) when it cannot do that. </summary>
	PendingAction? BuildScripted( int seat, string title, IReadOnlyList<string> picks, string? target, out string? error ) {
		error = null;
		Spirit spirit = Spirits[seat];
		if( _gameOver is not null ) { error = "The game is over."; return null; }
		if( !Lockstep.CanAct( seat ) ) { error = $"Seat {seat} has nothing to do: it is done with {Lockstep.Step}."; return null; }

		(ActionKind kind, Phase phase)? found = null;
		switch( Lockstep.Step ) {
			case SyncStep.Init:
				if( FindByTitle( spirit.GetActionMenu( Phase.Init ), title ) is not null ) found = (ActionKind.Init, Phase.Init);
				break;
			case SyncStep.Growth:
				if( _growth[seat] == GrowthStage.Actions ) {
					if( FindByTitle( spirit.GetGrowthMenu(), title ) is not null ) found = (ActionKind.Growth, Phase.Growth);
				}
				else if( title == PlayCardsAction )
					found = (ActionKind.PlayCards, Phase.Growth);
				if( _growth[seat] == GrowthStage.Actions && title == EndGrowthAction && !spirit.HasMoreGrowthActions )
					found = (ActionKind.EndGrowth, Phase.Growth);
				break;
			case SyncStep.Fast:
			case SyncStep.Slow:
				Phase speed = Lockstep.Step == SyncStep.Fast ? Phase.Fast : Phase.Slow;
				if( FindByTitle( spirit.GetActionMenu( speed ), title ) is not null ) found = (ActionKind.Power, speed);
				break;
			case SyncStep.Invaders:
				if( seat == Lockstep.InvaderSeat && ( NextInvaderAction ?? _invader?.Peek() )?.Label == title ) found = (ActionKind.Invader, Phase.Invaders);
				break;
			case SyncStep.TimePasses:
				if( title == TimePassesAction && !SingleSpirit && 0 < GameState.TimePassesPromptsFor( spirit ).Length ) found = (ActionKind.TimePasses, Phase.Slow);
				break;
		}
		if( found is null ) { error = $"'{title}' is not something seat {seat} can do in {Lockstep.Step}."; return null; }

		// (its id is only used up when it is kept waiting for another spirit: a step, a rejection or a commit leaves the game as it would be)
		// (a Fast or Slow action can be chosen together with its target, a land or a spirit: then its first targeting is not asked)
		var action = new PendingAction { Id = _nextPendingId, OwnerSeat = seat, Kind = found.Value.kind, Phase = found.Value.phase, ActionTitle = title,
			TargetText = found.Value.kind == ActionKind.Power ? target : null };
		action.Picks.AddRange( picks.Select( text => (seat, text) ) );
		return action;
	}

	/// <summary> Runs the work as the only thing that touches the game, on its own execution context, without a prompt timeout (no person is waited for). </summary>
	async Task<T> RunLocked<T>( Func<Task<T>> work ) {
		await _lock.WaitAsync();
		try {
			return await Task.Run( async () => {
				ActionScope.Initialize( GameState.RootScope );
				_runLog.Clear(); _runEntries.Clear();
				return await work();
			} );
		}
		finally {
			_lock.Release();
		}
	}

	#endregion Stepping and submitting an action built from picks

	/// <summary> A spirit or a land, by its text. </summary>
	IOption? FindTarget( string text )
		=> (IOption?)Spirits.FirstOrDefault( s => ( (IOption)s ).Text == text ) ?? ActionScope.Current.Spaces.FirstOrDefault( s => ( (IOption)s ).Text == text );

	/// <summary> Loads the game from the checkpoint and finds the action in it again (a new object), with the picks it has now. </summary>
	PendingAction RollBack( JsonObject checkpoint, PendingAction action ) {
		Load( checkpoint );
		_runLog.Clear(); _runEntries.Clear(); // (what the undone run logged did not happen)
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
							if( _refuseLivePrompts ) {
								// Ending Growth can ask the spirit something. Try it as an action built from picks: when it asks nothing it is simply done,
								// when it asks the spirit, the spirit builds it (its menu), and when it asks another spirit that one is asked on its side channel.
								var ending = new PendingAction { Id = _nextPendingId, OwnerSeat = seat, Kind = ActionKind.EndGrowth, Phase = Phase.Growth, ActionTitle = EndGrowthAction };
								PendingRun ended = await RunPendingCoreAsync( ending, interactive: false, scripted: true, dryRun: false );
								switch( ended.Outcome ) {
									case RunOutcome.Finished:
										_growth[seat] = GrowthStage.PlayCards;
										Committed( seat );
										break;
									case RunOutcome.Asked when ended.Needs!.Seat == seat:
										return new PendingMenu( MenuKind.EndGrowth, [] );
									case RunOutcome.Asked:
										++_nextPendingId; // it is kept, waiting for the other spirit
										continue;
									default:
										throw new InvalidOperationException( "Ending Growth was dropped: " + ended.Mismatch?.Message );
								}
							}
							else {
								await spirit.EndGrowth();
								_growth[seat] = GrowthStage.PlayCards;
								Committed( seat );
							}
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

	/// <param name="action">What the spirit did, by its title, when the commit is one action it chose (it is kept with the commit for the log).</param>
	void Committed( int seat, string? action = null ) {
		++Version;
		_commits.Add( new CommittedAction( Version, seat, [.. _runLog] ) { Entries = [.. _runEntries], Step = Lockstep.Step.ToString(), Action = action ?? "" } );
		_runLog.Clear(); _runEntries.Clear();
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
				_runLog.Clear(); _runEntries.Clear();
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
