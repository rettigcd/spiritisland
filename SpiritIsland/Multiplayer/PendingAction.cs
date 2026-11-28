namespace SpiritIsland.Multiplayer;

/// <summary> What a spirit that is waited on is asked: one decision of another spirit's action, with its options. </summary>
/// <param name="Id">Names the action; passed to <see cref="MultiplayerGame.AnswerAsync"/>.</param>
/// <param name="OwnerSeat">The spirit whose action it is (the one that started it).</param>
/// <param name="Seat">The spirit that has to decide.</param>
/// <param name="Options">The text of each option; answer with its position.</param>
/// <param name="CanBeAnsweredByOwner">True once the spirit has taken too long (<see cref="MultiplayerGame.PendingTimeout"/>): the owner may pick for it.</param>
public record PendingQuestion( int Id, int OwnerSeat, int Seat, string ActionTitle, string Prompt, string[] Options, bool CanBeAnsweredByOwner );

/// <summary>
/// An action that needs a decision from a spirit other than the one that started it. Only its picks are kept (each tagged with the seat that
/// made it, matched again by option text), never a suspended task: to go on, the action is run again from its start with the picks, until
/// it needs a pick that is not there (it asks that spirit) or finishes (it is committed). See docs/multi-spirit/Current-Plan.md.
/// </summary>
/// <summary> What a <see cref="PendingAction"/> is: the thing the spirit picked from its menu. </summary>
enum ActionKind {
	/// <summary> A Fast or Slow action (a power, an innate, a special action): its title is in the menu of the phase. </summary>
	Power,
	/// <summary> A Growth action. </summary>
	Growth,
	/// <summary> An Init action (placing the starting presence). </summary>
	Init,
	/// <summary> Playing the cards of the Growth step (one grouped action: it has no title). </summary>
	PlayCards,
	/// <summary> An action of the Invader phase, played by seat 0. </summary>
	Invader,
	/// <summary> The spirit's next time-passes prompt (Reclaim 1 instead of discard). It has no title: see <see cref="MultiplayerGame.TimePassesAction"/>. </summary>
	TimePasses,
}

class PendingAction {

	public int Id { get; init; }
	public int OwnerSeat { get; init; }
	public Phase Phase { get; init; }
	public string ActionTitle { get; init; } = "";

	public ActionKind Kind { get; init; }

	/// <summary> True for an action of the Invader phase (<see cref="InvaderAction"/>, played by seat 0), not a spirit's own action. </summary>
	public bool IsInvader => Kind == ActionKind.Invader;

	/// <summary>
	/// The text of the target picked together with the action (<see cref="Spirit.CombineActionsAndTargets"/>), a spirit or a land; null if none.
	/// It is found again each time the action is run: the object itself is not kept, since a rolled back game may have new ones.
	/// </summary>
	public string? TargetText { get; init; }

	/// <summary> Every pick so far, in the order they were made. </summary>
	public List<(int Seat, string Text)> Picks { get; } = [];

	/// <summary> The seat being asked now; null while the action is running (it has no question). </summary>
	public int? AskedSeat { get; set; }
	public string Prompt { get; set; } = "";
	public string[] Options { get; set; } = [];
	public DateTimeOffset AskedAt { get; set; }

	/// <summary> Seats that were done with the step and were reopened to answer this action: they are marked done again when it ends. </summary>
	public List<int> Reopened { get; } = [];

	public void ClearQuestion() {
		AskedSeat = null;
		Prompt = "";
		Options = [];
	}

	public JsonObject ToJson() => new() {
		["Id"] = Id,
		["Owner"] = OwnerSeat,
		["Phase"] = (int)Phase,
		["Title"] = ActionTitle,
		["Kind"] = (int)Kind,
		["Target"] = TargetText,
		["Picks"] = new JsonArray( Picks.Select( p => (JsonNode)new JsonArray( p.Seat, p.Text ) ).ToArray() ),
		["Asked"] = AskedSeat,
		["Prompt"] = Prompt,
		["Options"] = new JsonArray( Options.Select( o => (JsonNode)o ).ToArray() ),
		["AskedAt"] = AskedAt.ToString( "O" ),
		["Reopened"] = new JsonArray( Reopened.Select( s => (JsonNode)s ).ToArray() ),
	};

	public static PendingAction FromJson( JsonObject json ) {
		var action = new PendingAction {
			Id = json["Id"]!.GetValue<int>(),
			OwnerSeat = json["Owner"]!.GetValue<int>(),
			Phase = (Phase)json["Phase"]!.GetValue<int>(),
			ActionTitle = json["Title"]!.GetValue<string>(),
			Kind = json["Kind"] is JsonNode kind ? (ActionKind)kind.GetValue<int>() : json["Invader"]?.GetValue<bool>() == true ? ActionKind.Invader : ActionKind.Power,
			TargetText = json["Target"]?.GetValue<string>(),
			AskedSeat = json["Asked"]?.GetValue<int>(),
			Prompt = json["Prompt"]!.GetValue<string>(),
			Options = [.. json["Options"]!.AsArray().Select( o => o!.GetValue<string>() )],
			AskedAt = DateTimeOffset.Parse( json["AskedAt"]!.GetValue<string>(), null, System.Globalization.DateTimeStyles.RoundtripKind ),
		};
		foreach( JsonNode? pick in json["Picks"]!.AsArray() )
			action.Picks.Add( (pick![0]!.GetValue<int>(), pick[1]!.GetValue<string>()) );
		foreach( JsonNode? seat in json["Reopened"]!.AsArray() )
			action.Reopened.Add( seat!.GetValue<int>() );
		return action;
	}
}

/// <summary> A pick that does not fit the game any more (the option is not offered, or another spirit is asked): the action starts over. </summary>
class PickMismatchException( string message ) : Exception( message ) {
	/// <summary> The position of the pick that does not fit; null when no pick is to blame (the action is not available any more). </summary>
	public int? PickIndex { get; init; }
}

/// <summary>
/// One spirit's side of running an action with its picks: answers each decision from the script, in order; at the end of the script the
/// spirit that started the action is asked as usual while the action is first run (<paramref name="interactive"/>), and every other case
/// stops with <see cref="NeedsPickException"/>.
/// </summary>
sealed class ActionPicks( PendingAction action, bool interactive, int seat, PickCursor cursor ) : IPickSource {

	public IOption? Next( IDecisionPlus decision ) {
		// The run has stopped at a decision that has no pick: whatever runs while the action unwinds (an end-of-action hook of the spirit's
		// special rules, say) must not ask anybody or record a pick. It gets the same answer.
		if( cursor.Needs is not null )
			throw cursor.Needs;
		if( cursor.Position < action.Picks.Count ) {
			var (pickSeat, text) = action.Picks[cursor.Position];
			if( pickSeat != seat )
				throw new PickMismatchException( $"Pick {cursor.Position} was made by seat {pickSeat} but seat {seat} is asked: {decision.Prompt} (picks: {Describe()})" ) { PickIndex = cursor.Position };
			IOption option = decision.Options.FirstOrDefault( o => o.Text == text )
				?? throw new PickMismatchException( $"'{text}' is not offered for: {decision.Prompt} (picks: {Describe()})" ) { PickIndex = cursor.Position };
			++cursor.Position;
			return option;
		}
		if( interactive && seat == action.OwnerSeat )
			return null; // the person playing the action answers, as always
		throw ( cursor.Needs = new NeedsPickException( seat, decision ) );
	}

	string Describe() => string.Join( " | ", action.Picks.Select( p => $"{p.Seat}:{p.Text}" ) );

	public void Chosen( IOption option ) {
		action.Picks.Add( (seat, option.Text) );
		++cursor.Position;
	}
}

/// <summary> How far along the picks of an action a run has got (shared by every spirit's <see cref="ActionPicks"/>). </summary>
sealed class PickCursor {
	public int Position;

	/// <summary> The first decision that had no pick: where the run stopped. </summary>
	public NeedsPickException? Needs;
}
