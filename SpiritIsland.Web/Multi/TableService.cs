using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Multi;

/// <summary>
/// What a seat at a started table sees and does (docs/web-multi-player/plan.md, steps 4 and 5): its view, building an action step by step,
/// submitting it, and answering the questions other spirits' actions leave for it. Each call proves the seat by its token, then runs on the
/// saved game through <see cref="MultiGameHost"/>. A failed call throws <see cref="LobbyException"/>.
/// </summary>
public sealed class TableService( MultiGameHost host, SeatPresence presence ) {

	/// <summary> The table as this seat sees it. Also moves the seat on past anything it has no choice about (see <see cref="MultiplayerGame.AdvanceAsync"/>). </summary>
	public Task<TableView> ViewAsync( string id, string token )
		=> RunSeatAsync( id, token, async ( game, seat, record ) => {
			if( record.Over ) return await BuildTableAsync( game, seat, record, new PendingMenu( MenuKind.GameOver, [] ) );
			await RunInvaderPhaseAsync( game );
			return await BuildTableAsync( game, seat, record, await game.AdvanceAsync( game.Spirits[seat] ) );
		} );

	public Task<StaticView> StaticAsync( string id, string token )
		=> RunSeatAsync( id, token, ( game, seat, record ) => Task.FromResult( StaticViewBuilder.Build( game.GameState ) ) );

	/// <summary>
	/// What the picks so far need next. Nothing is applied. Once the picks have drawn power cards (the player has seen them), they are kept for the
	/// seat (see <see cref="DrewCards"/>): a request that leaves them out is answered for them instead, and says so.
	/// </summary>
	public Task<StepView> StepAsync( string id, string token, StepRequest request )
		=> RunSeatAsync( id, token, async ( game, seat, record ) => {
			NotOver( record );
			DrewCards? drew = _drewCards.GetValueOrDefault( (id, seat) );
			bool refused = drew is not null && !drew.KeptBy( request );
			(StepResult step, GameView? preview, int flips) = await StepAndWatchAsync( game, seat, refused ? drew!.Picks : request );
			if( refused && step.Outcome == StepOutcome.Invalid ) { // the game changed under the picks that drew cards: they are gone, and so are those cards
				_drewCards.TryRemove( (id, seat), out _ );
				(drew, refused) = (null, false);
				(step, preview, flips) = await StepAndWatchAsync( game, seat, request );
			}
			else if( drew is not null && step.Outcome == StepOutcome.Invalid && ( step.BadPick is null || step.BadPick < drew.Picks.Picks.Length ) ) {
				_drewCards.TryRemove( (id, seat), out _ ); // (the same: the picks that drew cards no longer fit)
				drew = null;
			}
			else if( step.Outcome == StepOutcome.NeedsPick && flips > ( drew?.Flips ?? 0 ) ) // these picks have just drawn cards
				_drewCards[(id, seat)] = drew = new DrewCards( refused ? drew!.Picks : request, flips );
			return new StepView( step.Outcome.ToString(), step.Next is null ? null : DecisionOf( game, seat, step.Next ), step.BadPick, step.Why,
				step.Outcome == StepOutcome.NeedsPick ? preview : null, drew?.Picks, refused ? Oracle.OracleService.UndoRefused : null );
		} );

	/// <summary> Steps the action, and counts the power cards flipped (seen) on the way. </summary>
	static async Task<(StepResult Step, GameView? Preview, int Flips)> StepAndWatchAsync( MultiplayerGame game, int seat, StepRequest request ) {
		// the game as the picks so far leave it, for the player to see the action as it goes (a card played moves into play)
		GameView? preview = null;
		int flips = 0;
		void Capture() => preview = GameViewBuilder.Build( game.GameState, game.Spirits[seat], hideOthersCards: true );
		void Watch( Log.ILogEntry entry ) { if( entry is Log.PowerCardsFlipped ) Interlocked.Increment( ref flips ); }
		game.StepReachedADecision += Capture;
		game.GameState.NewLogEntry += Watch;
		try {
			StepResult step = await game.StepAsync( game.Spirits[seat], request.Action, request.Picks, request.Target );
			return (step, preview, flips);
		}
		finally {
			game.StepReachedADecision -= Capture;
			game.GameState.NewLogEntry -= Watch;
		}
	}

	/// <summary>
	/// The picks of a seat's action in progress that drew power cards: the player has seen the cards, so can't take those picks back and draw again
	/// (looking at both decks, say). Nothing of an action in progress is saved, so this is kept here, until the action is submitted; a server
	/// restart forgets it. <see cref="Flips"/> is how many times cards were flipped on the way, to tell when later picks draw more.
	/// </summary>
	sealed record DrewCards( StepRequest Picks, int Flips ) {
		/// <summary> The request goes on from these picks (it keeps them). </summary>
		public bool KeptBy( StepRequest request ) => request.Action == Picks.Action && request.Target == Picks.Target
			&& Picks.Picks.Length <= request.Picks.Length && request.Picks.Take( Picks.Picks.Length ).SequenceEqual( Picks.Picks );
	}
	readonly System.Collections.Concurrent.ConcurrentDictionary<(string Table, int Seat), DrewCards> _drewCards = new();

	/// <summary> Commits the action (or keeps it waiting for another spirit), against the newest game. </summary>
	public Task<SubmitView> SubmitAsync( string id, string token, SubmitRequest request )
		=> RunSeatAsync( id, token, async ( game, seat, record ) => {
			NotOver( record );
			Spirit spirit = game.Spirits[seat];
			if( _drewCards.GetValueOrDefault( (id, seat) ) is { } drew && !drew.KeptBy( new StepRequest( request.Action, request.Picks, request.Target ) ) )
				return new SubmitView( SubmitOutcome.Rejected.ToString(), null, null, Oracle.OracleService.UndoRefused, [],
					await BuildTableAsync( game, seat, record, await game.AdvanceAsync( spirit ) ) );
			SubmitResult result = await game.SubmitAsync( spirit, request.Version, request.Action, request.Picks, request.Target );
			if( result.Outcome is SubmitOutcome.Accepted or SubmitOutcome.WaitingForAnotherSpirit )
				_drewCards.TryRemove( (id, seat), out _ ); // (the action is done with: its cards are no secret)
			await RunInvaderPhaseAsync( game );
			PendingMenu menu = await game.AdvanceAsync( spirit );
			return new SubmitView(
				result.Outcome.ToString(), result.Next is null ? null : DecisionOf( game, seat, result.Next ), result.BadPick, result.Why,
				SinceFromTheLog( game, record, seat, request.Version, result.Outcome ),
				await BuildTableAsync( game, seat, record, menu ) );
		} );

	/// <summary> Answers a question that another spirit's action left for this seat (or, when it has taken too long, for the spirit that action waits for). </summary>
	public Task<TableView> AnswerAsync( string id, string token, AnswerRequest request )
		=> RunSeatAsync( id, token, async ( game, seat, record ) => {
			NotOver( record );
			Spirit spirit = game.Spirits[seat];
			PendingQuestion question = game.QuestionsFor( spirit ).FirstOrDefault( q => q.Id == request.QuestionId )
				?? throw new LobbyException( LobbyFailure.Conflict, "That question is not waiting for this seat any more." );
			int option = Array.IndexOf( question.Options, request.Option );
			if( option < 0 ) throw new LobbyException( LobbyFailure.Invalid, $"'{request.Option}' is not one of the options." );
			await game.AnswerAsync( spirit, request.QuestionId, option );
			await RunInvaderPhaseAsync( game );
			return await BuildTableAsync( game, seat, record, await game.AdvanceAsync( spirit ) );
		} );

	/// <summary>
	/// The Invader phase runs by itself: seat 0 starts each of its actions, but none of them is a choice, so whenever a call reaches the phase the server
	/// resolves its actions one after another (and ends the phase), whoever made the call and whether or not seat 0 is connected. It stops at an action
	/// that needs a decision: seat 0's own (its menu then offers the action, and its client starts it), or another spirit's (asked on its side channel; the
	/// phase goes on once it is answered).
	/// </summary>
	static async Task RunInvaderPhaseAsync( MultiplayerGame game ) {
		Spirit invaderSeat = game.Spirits[Lockstep.InvaderSeat];
		for( int action = 0; action < 200 && game.Result is null; ++action ) {
			await game.AdvanceAsync( invaderSeat ); // (finds the next Invader action, or ends the phase when there is none)
			if( game.Step != SyncStep.Invaders || game.UpcomingInvaderAction is not string next ) return;
			SubmitResult result = await game.SubmitAsync( invaderSeat, game.Version, next, [] );
			if( result.Outcome != SubmitOutcome.Accepted ) return; // it needs a decision: seat 0's own, or another spirit's
		}
	}

	/// <summary> A game that has ended takes no more actions. (The engine does not save a game as ended, so the record says so.) </summary>
	static void NotOver( MultiGameRecord record ) {
		if( record.Over ) throw new LobbyException( LobbyFailure.Conflict, "The game is over." );
	}

	/// <summary>
	/// Gives up a seat so that somebody else can take it. A player can hand over their own seat at any time; another seat can hand it over once its
	/// player has been away for the set time; a vacant seat can be handed over again (a new claim link). The seat keeps its spirit and everything the
	/// game holds for it; its token stops working; the claim link in the answer lets whoever opens it claim the seat.
	/// </summary>
	public async Task<HandOverView> HandOverAsync( string id, string token, int target ) {
		MultiGameRecord record = host.Find( id ) ?? throw new LobbyException( LobbyFailure.NotFound, $"No game '{id}'." );
		int caller = string.IsNullOrEmpty( token ) ? -1 : Array.FindIndex( record.Seats, s => s.Token == token );
		if( caller < 0 ) throw new LobbyException( LobbyFailure.Forbidden, "That token does not belong to a seat at this table." );
		if( (uint)target >= (uint)record.Seats.Length ) throw new LobbyException( LobbyFailure.Invalid, "There is no such seat." );
		presence.Touch( id, caller );

		if( target != caller && !record.Seats[target].Vacant && !presence.IsAbsent( id, target ) )
			throw new LobbyException( LobbyFailure.Conflict, $"{record.Seats[target].Name} has not been away for {presence.AbsentAfter.TotalMinutes:0.#} minutes." );

		string code = NewToken();
		HandOverView? handedOver = await host.UpdateRecordAsync( id, current => {
			if( current.Over ) throw new LobbyException( LobbyFailure.Conflict, "The game is over." );
			SeatRecord[] seats = [.. current.Seats];
			seats[target] = new SeatRecord( "", "(vacant)", code );
			return (current with { Seats = seats }, new HandOverView( code ));
		} );
		presence.Reset( id, target );
		return handedOver ?? throw new LobbyException( LobbyFailure.NotFound, $"No game '{id}'." );
	}

	/// <summary> Takes a vacant seat with the claim code from its link. The new player gets the seat's new token. </summary>
	public async Task<JoinedView> ClaimAsync( string id, ClaimRequest request ) {
		string name = request.Name?.Trim() ?? "";
		if( name.Length is 0 or > 30 ) throw new LobbyException( LobbyFailure.Invalid, "A name is 1 to 30 characters." );
		string newToken = NewToken();
		JoinedView? joined = await host.UpdateRecordAsync( id, current => {
			int seat = string.IsNullOrEmpty( request.Code ) ? -1 : Array.FindIndex( current.Seats, s => s.ClaimCode is not null && s.ClaimCode == request.Code );
			if( seat < 0 ) throw new LobbyException( LobbyFailure.Forbidden, "That claim link does not work (it may have been used, or the seat handed over again)." );
			SeatRecord[] seats = [.. current.Seats];
			seats[seat] = new SeatRecord( newToken, name );
			return (current with { Seats = seats }, new JoinedView( seat, newToken ));
		} );
		if( joined is null ) throw new LobbyException( LobbyFailure.NotFound, $"No game '{id}'." );
		presence.Reset( id, joined.Seat );
		return joined;
	}

	static string NewToken() => Convert.ToHexString( System.Security.Cryptography.RandomNumberGenerator.GetBytes( 16 ) ).ToLowerInvariant();

	#region building the views

	async Task<TableView> BuildTableAsync( MultiplayerGame game, int seat, MultiGameRecord record, PendingMenu menu ) {
		Spirit spirit = game.Spirits[seat];
		GameState gs = game.GameState;
		return new TableView(
			record.Id, game.Version, game.Step.ToString(), seat,
			[.. record.Seats.Select( ( s, i ) => new TableSeatView( s.Name, game.Spirits[i].SpiritName, game.Lockstep.IsDone( i ), s.Vacant,
				!s.Vacant && presence.IsConnected( record.Id, i ), s.Vacant ? 0 : (int)presence.AwayFor( record.Id, i ).TotalSeconds ) )],
			await MenuOfAsync( game, spirit, menu ),
			[.. game.QuestionsFor( spirit ).Select( q => new QuestionView( q.Id, q.OwnerSeat, q.Seat, q.ActionTitle, q.Prompt, q.Options, q.CanBeAnsweredByOwner && q.Seat != seat ) )],
			GameViewBuilder.Build( gs, spirit, hideOthersCards: true ),
			game.Result is { } over ? new ResultView( over.Result.ToString(), over.Cause )
				: record.Over ? new ResultView( record.OverOutcome ?? "Over", record.OverCause ?? "" ) : null,
			StaticViewBuilder.Build( gs ).StaticVersion,
			LogShown( game, record ),
			game.WaitingActionOf( spirit ) is { } waiting
				? new WaitingView( waiting.Seat, waiting.ActionTitle, waiting.Prompt, Math.Max( 0, (int)Math.Ceiling( ( waiting.AnswerableFrom - game.Clock() ).TotalSeconds ) ) ) : null,
			game.UpcomingInvaderAction,
			(int)presence.AbsentAfter.TotalSeconds );
	}

	/// <summary>
	/// What the other spirits committed after the version a rejected action was built on, with what each logged. Built from the table's saved log: the
	/// engine keeps its own list in memory only, and each call here loads the game afresh, so that list would always be empty.
	/// </summary>
	static CommittedView[] SinceFromTheLog( MultiplayerGame game, MultiGameRecord record, int seat, int version, SubmitOutcome outcome )
		=> outcome != SubmitOutcome.Rejected ? [] : [.. LogShown( game, record )
			.Where( l => version < l.Version && l.Seat != seat && l.Kind is not ("move" or "choice") ) // (the board shows the moves, and the picks are detail: the notice is for what they meant)
			.GroupBy( l => (l.Version, l.Seat) )
			.Select( g => new CommittedView( g.Key.Version, g.Key.Seat, [.. g.Select( l => l.Text )] ) )];

	/// <summary> The log as it is after this call: what was saved, and what this call has committed so far (saved when the call ends). </summary>
	static TableLogLine[] LogShown( MultiplayerGame game, MultiGameRecord record ) {
		TableLogLine[] log = [.. record.Log ?? [], .. MultiGameHost.LogOf( game.CommittedSince( record.Version ) )];
		return log[Math.Max( 0, log.Length - ShownLines )..];
	}

	const int ShownLines = 300;

	static async Task<MenuView> MenuOfAsync( MultiplayerGame game, Spirit spirit, PendingMenu menu ) {
		string[] actions = menu.Kind switch {
			MenuKind.Init or MenuKind.Growth => MultiplayerGame.MenuTitles( menu.Options ),
			MenuKind.Fast or MenuKind.Slow => [.. MultiplayerGame.MenuTitles( menu.Options ), MultiplayerGame.DoneAction],
			MenuKind.PlayCards => [MultiplayerGame.PlayCardsAction],
			MenuKind.Invaders => game.NextInvaderAction is { } next ? [next.Label] : [],
			MenuKind.TimePasses => [MultiplayerGame.TimePassesAction],
			MenuKind.EndGrowth => [MultiplayerGame.EndGrowthAction],
			_ => [],
		};
		if( menu.Kind is not (MenuKind.Fast or MenuKind.Slow or MenuKind.Growth) )
			return new MenuView( menu.Kind.ToString(), actions, menu.WaitingOn ?? [] );

		// The choices together with what each could target, so a power can be dragged onto a land and a growth action onto the spirit.
		string[] titles = MultiplayerGame.MenuTitles( menu.Options );
		IOption[] combined = await game.CombinedMenuAsync( spirit, menu );
		var options = new List<OptionView>();
		var acts = new List<MenuAct>();
		foreach( IOption choice in combined ) {
			IActionFactory? action = choice is TargetedAction targeted ? targeted.Action : choice as IActionFactory;
			int index = action is null ? -1 : Array.IndexOf( menu.Options, action );
			if( index < 0 ) continue;
			string id = choice is TargetedAction t ? $"{titles[index]} => {t.Target.Text}" : titles[index];
			options.Add( new OptionView( id, choice.Text, OptionTargets.For( choice, spirit ), CardOf( choice ) ) );
			acts.Add( new MenuAct( id, titles[index], choice is TargetedAction t2 ? t2.Target.Text : null ) );
		}
		if( menu.Kind != MenuKind.Growth ) {
			options.Add( new OptionView( MultiplayerGame.DoneAction, "Done", new OptionTarget( "other" ) ) );
			acts.Add( new MenuAct( MultiplayerGame.DoneAction, MultiplayerGame.DoneAction, null ) );
		}
		return new MenuView( menu.Kind.ToString(), actions, menu.WaitingOn ?? [], new DecisionView( menu.Kind.ToString(), [.. options] ), [.. acts] );
	}

	/// <summary> The decision as a client shows it. Another spirit's decision is only named: what that spirit chooses from is its own business. </summary>
	static StepDecisionView DecisionOf( MultiplayerGame game, int seat, NextDecision next ) {
		bool yours = next.Seat == seat;
		if( !yours || next.Decision is null )
			return new StepDecisionView( next.Seat, yours, new DecisionView( next.Prompt, [] ) );
		Spirit spirit = game.Spirits[seat];
		IDecision decision = next.Decision;
		string[] ids = PickIds.Of( decision.Options ); // (a pick names its option by this id: repeated texts are numbered)
		OptionView[] options = [.. decision.Options.Select( ( o, i ) => new OptionView(
			ids[i], o.Text, OptionTargets.For( o, spirit ) with { Use = CardUseOf( decision, o ) }, CardOf( o ) ) )];
		return new StepDecisionView( next.Seat, true, new DecisionView( decision.Prompt, options, PromptDetails.For( decision.Prompt ) ) );
	}

	/// <summary> What choosing a card does with it (play, add to hand, reclaim, forget, discard...), when the decision is a choice of cards. </summary>
	static string? CardUseOf( IDecision decision, IOption option )
		=> decision is SpiritIsland.A.PowerCard cards && option is PowerCard card && cards.CardOptions.Contains( card ) ? cards.Use( card ).ToString() : null;

	/// <summary> The card's details, for an option that is a card (or a card together with what it targets). </summary>
	static CardView? CardOf( IOption option )
		=> ( option is TargetedAction act ? act.Action : option ) is PowerCard card ? GameViewBuilder.CardOf( card ) : null;

	#endregion

	/// <summary> Finds the seat the token belongs to, then runs the call on the saved game. </summary>
	async Task<T> RunSeatAsync<T>( string id, string token, Func<MultiplayerGame, int, MultiGameRecord, Task<T>> call ) where T : class {
		MultiGameRecord record = host.Find( id ) ?? throw new LobbyException( LobbyFailure.NotFound, $"No game '{id}'." );
		int seat = Array.FindIndex( record.Seats, s => s.Token == token );
		if( seat < 0 || string.IsNullOrEmpty( token ) )
			throw new LobbyException( LobbyFailure.Forbidden, "That token does not belong to a seat at this table." );
		presence.Touch( id, seat ); // (any call by the seat says it is here)
		return await host.RunAsync( id, game => call( game, seat, record ) ) ?? throw new LobbyException( LobbyFailure.NotFound, $"No game '{id}'." );
	}
}
