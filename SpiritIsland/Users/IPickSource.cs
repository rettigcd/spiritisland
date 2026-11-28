namespace SpiritIsland;

/// <summary>
/// Answers a spirit's decisions from a script instead of asking its user (see <see cref="UserGateway.PickSource"/>). Used by an action that
/// involves more than one spirit: it is replayed with the picks made so far, and stops where a pick is still missing.
/// </summary>
public interface IPickSource {

	/// <summary>
	/// Called for a decision that the user would have to answer (not for one that has no options or only one). Returns the option to take;
	/// null to ask the user as usual; or throws <see cref="NeedsPickException"/> when the pick is not there yet.
	/// </summary>
	IOption? Next( IDecisionPlus decision );

	/// <summary> Called with the option the user picked, when <see cref="Next"/> returned null. </summary>
	void Chosen( IOption option );
}

/// <summary> Thrown by an <see cref="IPickSource"/> where a decision has no pick yet: the action cannot go on until somebody answers. </summary>
public class NeedsPickException( int seat, IDecisionPlus decision ) : Exception( "A decision needs a pick: " + decision.Prompt ) {
	/// <summary> The seat of the spirit that has to decide. </summary>
	public int Seat { get; } = seat;
	public IDecisionPlus Decision { get; } = decision;
}
