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

/// <summary> Thrown for a decision that is asked of a spirit outside of an action that a client builds from picks, when nobody is there to answer it. </summary>
public class LivePromptException( string spirit, string prompt ) : Exception( $"{spirit} was asked '{prompt}' outside of an action built from picks, and nobody can answer it." ) {
	public string Spirit { get; } = spirit;
	public string Prompt { get; } = prompt;
}

/// <summary> Answers nothing: a decision that reaches it is one that would otherwise wait for a person for ever. See <see cref="MultiplayerGame.RefuseLivePrompts"/>. </summary>
sealed class RefusePicks( string spirit ) : IPickSource {
	public IOption? Next( IDecisionPlus decision ) => throw new LivePromptException( spirit, decision.Prompt );
	public void Chosen( IOption option ) { }
}
