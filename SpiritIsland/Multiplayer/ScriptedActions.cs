using SpiritIsland.SinglePlayer;

namespace SpiritIsland.Multiplayer;

// What a client gets back when it asks a game to step or submit an action that it built from picks (docs/multi-player/plan.md, stepwise replay).

/// <summary> A decision that an action has reached and that has no pick yet. </summary>
/// <param name="Seat">The spirit that has to decide: the player's own, or another spirit (the action then waits for it).</param>
/// <param name="Options">The text of each option; a pick is the text of one of them.</param>
public record NextDecision( int Seat, string Prompt, string[] Options ) {
	/// <summary>
	/// The engine's decision itself, for a client that shows more than the text of the options (what each one points at). It belongs to the game
	/// as it was when the action was built; read it before the next call on the game. Not part of a saved game.
	/// </summary>
	public IDecision? Decision { get; init; }
}

/// <summary> One action that was committed: the version the game had after it, the spirit that did it, and what it logged. </summary>
public record CommittedAction( int Version, int Seat, string[] Log ) {
	/// <summary> The log entries themselves, for a client that shows them by kind (<see cref="Log"/> is their text). </summary>
	public SpiritIsland.Log.ILogEntry[] Entries { get; init; } = [];

	/// <summary> The step the game was in when it was committed (the Invader phase's actions are all committed by seat 0, but are not that spirit's own). </summary>
	public string Step { get; init; } = "";

	/// <summary> What the spirit chose to do (an action's title, or "Done"); empty for a commit that is not one action of its own choosing. </summary>
	public string Action { get; init; } = "";
}

/// <summary> What <see cref="MultiplayerGame.StepAsync"/> found. Nothing was applied in any case. </summary>
public enum StepOutcome {
	/// <summary> The picks are all there is to the action: submitting them would commit it. </summary>
	Complete,
	/// <summary> The action needs one more pick, at <see cref="StepResult.Next"/> (of this spirit, or of another one). </summary>
	NeedsPick,
	/// <summary> A pick does not fit (<see cref="StepResult.BadPick"/>), or the action is not available. </summary>
	Invalid,
}

/// <param name="Version">The game's checkpoint version when it was asked.</param>
/// <param name="Next">For <see cref="StepOutcome.NeedsPick"/>: the decision that needs a pick.</param>
/// <param name="BadPick">For <see cref="StepOutcome.Invalid"/>: the position of the pick that does not fit, if one is to blame.</param>
/// <param name="Why">For <see cref="StepOutcome.Invalid"/>: what is wrong.</param>
public record StepResult( StepOutcome Outcome, int Version, NextDecision? Next = null, int? BadPick = null, string? Why = null );

/// <summary> What <see cref="MultiplayerGame.SubmitAsync"/> did. </summary>
public enum SubmitOutcome {
	/// <summary> Every pick fitted and the action was committed: the version went up. </summary>
	Accepted,
	/// <summary> The picks fitted and were kept, and the action reached a decision of another spirit: it waits for it (see <see cref="MultiplayerGame.QuestionsFor"/>). Nothing was applied yet. </summary>
	WaitingForAnotherSpirit,
	/// <summary> The picks ran out at a decision of this spirit's own: nothing was applied and nothing was kept; <see cref="SubmitResult.Next"/> is the decision. </summary>
	Incomplete,
	/// <summary> A pick no longer fits (or the action is not available): nothing was applied and the game is as it was. Build it again. </summary>
	Rejected,
}

/// <param name="Version">The game's version now.</param>
/// <param name="Menu">For <see cref="SubmitOutcome.Accepted"/> and <see cref="SubmitOutcome.WaitingForAnotherSpirit"/>: the spirit's next menu, as <see cref="MultiplayerGame.AdvanceAsync"/> gives it.</param>
/// <param name="Next">For <see cref="SubmitOutcome.Incomplete"/> and <see cref="SubmitOutcome.WaitingForAnotherSpirit"/>: the decision that has no pick.</param>
/// <param name="BadPick">For <see cref="SubmitOutcome.Rejected"/>: the position of the pick that does not fit, if one is to blame.</param>
/// <param name="Why">For <see cref="SubmitOutcome.Rejected"/>: what is wrong.</param>
/// <param name="Since">For <see cref="SubmitOutcome.Rejected"/>: what the other spirits committed since the version the picks were built against.</param>
public record SubmitResult( SubmitOutcome Outcome, int Version, PendingMenu? Menu = null, NextDecision? Next = null, int? BadPick = null, string? Why = null, CommittedAction[]? Since = null );
