using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Multi;

/// <summary>
/// What a seat at a started table sees and does (docs/web-multi-player/plan.md, steps 4 and 5): its view, building an action step by step,
/// submitting it, and answering the questions other spirits' actions leave for it. Each call proves the seat by its token, then runs on the
/// saved game through <see cref="MultiGameHost"/>. A failed call throws <see cref="LobbyException"/>.
/// </summary>
public sealed class TableService( MultiGameHost host ) {

	/// <summary> The table as this seat sees it. Also moves the seat on past anything it has no choice about (see <see cref="MultiplayerGame.AdvanceAsync"/>). </summary>
	public Task<TableView> ViewAsync( string id, string token )
		=> RunSeatAsync( id, token, async ( game, seat, record ) => BuildTable( game, seat, record, await game.AdvanceAsync( game.Spirits[seat] ) ) );

	public Task<StaticView> StaticAsync( string id, string token )
		=> RunSeatAsync( id, token, ( game, seat, record ) => Task.FromResult( StaticViewBuilder.Build( game.GameState ) ) );

	/// <summary> What the picks so far need next. Nothing is applied. </summary>
	public Task<StepView> StepAsync( string id, string token, StepRequest request )
		=> RunSeatAsync( id, token, async ( game, seat, record ) => {
			StepResult step = await game.StepAsync( game.Spirits[seat], request.Action, request.Picks );
			return new StepView( step.Outcome.ToString(), step.Next is null ? null : DecisionOf( game, seat, step.Next ), step.BadPick, step.Why );
		} );

	/// <summary> Commits the action (or keeps it waiting for another spirit), against the newest game. </summary>
	public Task<SubmitView> SubmitAsync( string id, string token, SubmitRequest request )
		=> RunSeatAsync( id, token, async ( game, seat, record ) => {
			Spirit spirit = game.Spirits[seat];
			SubmitResult result = await game.SubmitAsync( spirit, request.Version, request.Action, request.Picks );
			PendingMenu menu = result.Menu ?? await game.AdvanceAsync( spirit );
			return new SubmitView(
				result.Outcome.ToString(), result.Next is null ? null : DecisionOf( game, seat, result.Next ), result.BadPick, result.Why,
				[.. ( result.Since ?? [] ).Select( c => new CommittedView( c.Version, c.Seat, c.Log ) )],
				BuildTable( game, seat, record, menu ) );
		} );

	/// <summary> Answers a question that another spirit's action left for this seat (or, when it has taken too long, for the spirit that action waits for). </summary>
	public Task<TableView> AnswerAsync( string id, string token, AnswerRequest request )
		=> RunSeatAsync( id, token, async ( game, seat, record ) => {
			Spirit spirit = game.Spirits[seat];
			PendingQuestion question = game.QuestionsFor( spirit ).FirstOrDefault( q => q.Id == request.QuestionId )
				?? throw new LobbyException( LobbyFailure.Conflict, "That question is not waiting for this seat any more." );
			int option = Array.IndexOf( question.Options, request.Option );
			if( option < 0 ) throw new LobbyException( LobbyFailure.Invalid, $"'{request.Option}' is not one of the options." );
			return BuildTable( game, seat, record, await game.AnswerAsync( spirit, request.QuestionId, option ) );
		} );

	#region building the views

	static TableView BuildTable( MultiplayerGame game, int seat, MultiGameRecord record, PendingMenu menu ) {
		Spirit spirit = game.Spirits[seat];
		GameState gs = game.GameState;
		return new TableView(
			record.Id, game.Version, game.Step.ToString(), seat,
			[.. record.Seats.Select( ( s, i ) => new TableSeatView( s.Name, game.Spirits[i].SpiritName, game.Lockstep.IsDone( i ) ) )],
			MenuOf( game, menu ),
			[.. game.QuestionsFor( spirit ).Select( q => new QuestionView( q.Id, q.OwnerSeat, q.Seat, q.ActionTitle, q.Prompt, q.Options, q.CanBeAnsweredByOwner && q.Seat != seat ) )],
			GameViewBuilder.Build( gs, spirit, hideOthersCards: true ),
			game.Result is { } over ? new ResultView( over.Result.ToString(), over.Cause ) : null,
			StaticViewBuilder.Build( gs ).StaticVersion );
	}

	static MenuView MenuOf( MultiplayerGame game, PendingMenu menu ) {
		string[] actions = menu.Kind switch {
			MenuKind.Init or MenuKind.Growth => MultiplayerGame.MenuTitles( menu.Options ),
			MenuKind.Fast or MenuKind.Slow => [.. MultiplayerGame.MenuTitles( menu.Options ), MultiplayerGame.DoneAction],
			MenuKind.PlayCards => [MultiplayerGame.PlayCardsAction],
			MenuKind.Invaders => game.NextInvaderAction is { } next ? [next.Label] : [],
			MenuKind.TimePasses => [MultiplayerGame.TimePassesAction],
			_ => [],
		};
		return new MenuView( menu.Kind.ToString(), actions, menu.WaitingOn ?? [] );
	}

	/// <summary> The decision as a client shows it. Another spirit's decision is only named: what that spirit chooses from is its own business. </summary>
	static StepDecisionView DecisionOf( MultiplayerGame game, int seat, NextDecision next ) {
		bool yours = next.Seat == seat;
		if( !yours || next.Decision is null )
			return new StepDecisionView( next.Seat, yours, new DecisionView( next.Prompt, [] ) );
		Spirit spirit = game.Spirits[seat];
		IDecision decision = next.Decision;
		OptionView[] options = [.. decision.Options.Select( o => new OptionView(
			o.Text, o.Text, OptionTargets.For( o, spirit ) with { Use = CardUseOf( decision, o ) }, CardOf( o ) ) )];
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
		return await host.RunAsync( id, game => call( game, seat, record ) ) ?? throw new LobbyException( LobbyFailure.NotFound, $"No game '{id}'." );
	}
}
