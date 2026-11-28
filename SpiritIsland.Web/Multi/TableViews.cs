using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Multi;

// What the table endpoints send and receive (docs/web-multi-player/plan.md, steps 4 and 5). Plain records only.

/// <summary> One place at a started table. </summary>
/// <param name="Done">The seat has nothing more to do in the current step.</param>
public sealed record TableSeatView( string Name, string Spirit, bool Done );

/// <summary>
/// What the seat can do now. <paramref name="Kind"/> is the engine's menu kind (Init, Growth, PlayCards, Fast, Slow, Invaders, TimePasses, Waiting, GameOver, Suspended).
/// <paramref name="Actions"/> are the names to send as <c>action</c> (an option of the menu, "Play cards", "Done", the next Invader action, "Time passes").
/// </summary>
/// <param name="WaitingOn">For a Waiting menu: the seats the step is waiting for.</param>
public sealed record MenuView( string Kind, string[] Actions, int[] WaitingOn );

/// <summary> A decision that another spirit's action needs this seat to answer (the side channel). </summary>
/// <param name="AskedBy">The seat whose action is waiting.</param>
/// <param name="CanAnswerForThem">This seat started the action and the other spirit has taken too long: the answer can be given for it.</param>
public sealed record QuestionView( int Id, int AskedBy, int Seat, string Action, string Prompt, string[] Options, bool CanAnswerForThem );

/// <param name="Version">Send this back with the next call: it names the game this player built on.</param>
/// <param name="Step">The lockstep step the table is in.</param>
/// <param name="Game">The island and the spirits as this seat may see them: other spirits' hands and discards are left out.</param>
public sealed record TableView(
	string GameId, int Version, string Step, int YourSeat, TableSeatView[] Seats, MenuView Menu, QuestionView[] Questions,
	GameView Game, ResultView? Result, string StaticVersion );

/// <summary> An action being built: its name and the picks made so far, in order. </summary>
public sealed record StepRequest( string Action, string[] Picks );

/// <param name="Version">The version the picks were built against (the <see cref="TableView.Version"/> last seen).</param>
public sealed record SubmitRequest( int Version, string Action, string[] Picks );

public sealed record AnswerRequest( int QuestionId, string Option );

/// <summary> A decision the action has reached. <paramref name="Seat"/> is the spirit that has to decide. </summary>
/// <param name="Decision">The decision with its options, for this seat's own decisions. For another spirit's, only its prompt: what that spirit chooses from is its own business.</param>
public sealed record StepDecisionView( int Seat, bool Yours, DecisionView Decision );

/// <param name="Outcome">"Complete", "NeedsPick" or "Invalid".</param>
/// <param name="BadPick">The position of the pick that does not fit.</param>
public sealed record StepView( string Outcome, StepDecisionView? Next, int? BadPick, string? Why );

public sealed record CommittedView( int Version, int Seat, string[] Log );

/// <param name="Outcome">"Accepted", "WaitingForAnotherSpirit", "Incomplete" or "Rejected".</param>
/// <param name="Next">For Incomplete (this seat's own decision) and WaitingForAnotherSpirit (the other spirit's).</param>
/// <param name="Since">For Rejected: what the other spirits committed after the version the picks were built against.</param>
/// <param name="Table">The table as it is now.</param>
public sealed record SubmitView( string Outcome, StepDecisionView? Next, int? BadPick, string? Why, CommittedView[] Since, TableView Table );
