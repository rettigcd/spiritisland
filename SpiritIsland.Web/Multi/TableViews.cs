using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Multi;

// What the table endpoints send and receive (docs/web-multi-player/plan.md, steps 4 and 5). Plain records only.

/// <summary> One place at a started table. </summary>
/// <param name="Done">The seat has nothing more to do in the current step.</param>
/// <param name="Vacant">Its player handed it over and nobody has claimed it yet; the table waits for it.</param>
/// <param name="Present">The player has the table open (an event stream is connected).</param>
/// <param name="AwaySeconds">How long the player has been away (0 while present).</param>
public sealed record TableSeatView( string Name, string Spirit, bool Done, bool Vacant, bool Present, int AwaySeconds );

/// <summary>
/// What the seat can do now. <paramref name="Kind"/> is the engine's menu kind (Init, Growth, PlayCards, Fast, Slow, Invaders, TimePasses, Waiting, GameOver, Suspended).
/// <paramref name="Actions"/> are the names to send as <c>action</c> (an option of the menu, "Play cards", "Done", the next Invader action, "Time passes").
/// </summary>
/// <param name="WaitingOn">For a Waiting menu: the seats the step is waiting for.</param>
/// <param name="Decision">The menu as a decision a client can show: each action, and for a Fast or Slow power one choice for each land or spirit it could target (so it can be dragged onto its target), with a Growth action targeting the spirit itself. Null when there is nothing to choose.</param>
/// <param name="Acts">What each option of <paramref name="Decision"/> means to send: the action's name and, for a choice made together with a target, the target.</param>
public sealed record MenuView( string Kind, string[] Actions, int[] WaitingOn, DecisionView? Decision = null, MenuAct[]? Acts = null );

/// <param name="Id">The option's id in the menu's decision.</param>
/// <param name="Action">The name to send as <c>action</c>.</param>
/// <param name="Target">The text to send as <c>target</c>, when the option is an action chosen together with its target.</param>
public sealed record MenuAct( string Id, string Action, string? Target );

/// <summary> This seat's own action that is waiting for another spirit's answer. </summary>
/// <param name="Seat">The spirit it waits for.</param>
/// <param name="AnswerableInSeconds">How long until this seat may answer for that spirit (0: it may now, and the question is in <see cref="TableView.Questions"/>).</param>
public sealed record WaitingView( int Seat, string Action, string Prompt, int AnswerableInSeconds );

/// <summary> A decision that another spirit's action needs this seat to answer (the side channel). </summary>
/// <param name="AskedBy">The seat whose action is waiting.</param>
/// <param name="CanAnswerForThem">This seat started the action and the other spirit has taken too long: the answer can be given for it.</param>
public sealed record QuestionView( int Id, int AskedBy, int Seat, string Action, string Prompt, string[] Options, bool CanAnswerForThem );

/// <param name="Version">Send this back with the next call: it names the game this player built on.</param>
/// <param name="Step">The lockstep step the table is in.</param>
/// <param name="Game">The island and the spirits as this seat may see them: other spirits' hands and discards are left out.</param>
public sealed record TableView(
	string GameId, int Version, string Step, int YourSeat, TableSeatView[] Seats, MenuView Menu, QuestionView[] Questions,
	GameView Game, ResultView? Result, string StaticVersion, TableLogLine[] Log, WaitingView? Waiting, string? InvaderNext, int AbsentAfterSeconds );

/// <summary> An action being built: its name and the picks made so far, in order. </summary>
/// <param name="Target">For a power chosen together with its target (a land or a spirit, by its text): the target, so the action does not ask for it.</param>
public sealed record StepRequest( string Action, string[] Picks, string? Target = null );

/// <param name="Version">The version the picks were built against (the <see cref="TableView.Version"/> last seen).</param>
public sealed record SubmitRequest( int Version, string Action, string[] Picks, string? Target = null );

public sealed record AnswerRequest( int QuestionId, string Option );

/// <summary> A decision the action has reached. <paramref name="Seat"/> is the spirit that has to decide. </summary>
/// <param name="Decision">The decision with its options, for this seat's own decisions. For another spirit's, only its prompt: what that spirit chooses from is its own business.</param>
public sealed record StepDecisionView( int Seat, bool Yours, DecisionView Decision );

/// <param name="Outcome">"Complete", "NeedsPick" or "Invalid".</param>
/// <param name="BadPick">The position of the pick that does not fit.</param>
/// <param name="Preview">For NeedsPick: the game as the picks so far leave it (nothing is applied: it is undone at once), so the action can be shown as it goes.</param>
/// <param name="Locked">The action and picks of this seat that drew power cards the player has seen, if any: they can't be undone.</param>
/// <param name="Note">Set when the request left out <paramref name="Locked"/>'s picks: the answer is for those picks instead, and this says why.</param>
public sealed record StepView( string Outcome, StepDecisionView? Next, int? BadPick, string? Why, GameView? Preview = null, StepRequest? Locked = null, string? Note = null );

public sealed record CommittedView( int Version, int Seat, string[] Log );

/// <param name="Outcome">"Accepted", "WaitingForAnotherSpirit", "Incomplete" or "Rejected".</param>
/// <param name="Next">For Incomplete (this seat's own decision) and WaitingForAnotherSpirit (the other spirit's).</param>
/// <param name="Since">For Rejected: what the other spirits committed after the version the picks were built against.</param>
/// <param name="Table">The table as it is now.</param>
public sealed record SubmitView( string Outcome, StepDecisionView? Next, int? BadPick, string? Why, CommittedView[] Since, TableView Table );

/// <param name="Seat">The seat to hand over: this seat (a player leaving), or another seat whose player has been away for the set time (<see cref="TableView.AbsentAfterSeconds"/>), or a vacant one (to get its claim link again).</param>
public sealed record HandOverRequest( int Seat );

/// <param name="ClaimCode">Whoever has it can claim the seat: the link is <c>#/table/{id}/claim/{code}</c>. It stops working when it is used or the seat is handed over again.</param>
public sealed record HandOverView( string ClaimCode );

public sealed record ClaimRequest( string Code, string Name );
