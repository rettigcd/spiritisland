namespace SpiritIsland.Log;

/// <summary>
/// Pieces taken out of a land: destroyed (by damage or an effect), removed, or abducted.
/// Moves, replacements and Presence have log entries of their own.
/// </summary>
public class TokenRemovedFromLand( string _land, string _token, int _count, RemoveReason _reason ) : ILogEntry {

	public LogLevel Level => LogLevel.Info;

	public string Msg( LogLevel _ ) => _count == 1
		? $"{_land}: {_token} {Verb}"
		: $"{_land}: {_count} {_token} {Verb}";

	string Verb => _reason switch {
		RemoveReason.Removed => "removed",
		RemoveReason.Abducted => "abducted",
		_ => "destroyed",
	};

	/// <summary> The entry for a removal, or null for one that isn't logged here. </summary>
	static public TokenRemovedFromLand? For( ILocation from, IToken token, int count, RemoveReason reason ) {
		string? land = from switch { Space space => space.SpaceSpec.Label, SpaceSpec spec => spec.Label, _ => null };
		if( count <= 0 || land is null || token is SpiritPresenceToken ) return null;
		bool logged = reason is RemoveReason.Removed or RemoveReason.Destroyed or RemoveReason.Abducted
			|| reason == DestroyingFromDamage.TriggerReason;
		return logged ? new TokenRemovedFromLand( land, token.Text, count, reason ) : null;
	}
}
