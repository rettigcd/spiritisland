using System.Text.Json;
using System.Text.Json.Nodes;
using SpiritIsland.SinglePlayer;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Oracle;

/// <summary>
/// What the server keeps for one game: the configuration that rebuilds it and the newest action-boundary checkpoint.
/// Nothing about an action in progress is kept - those picks live in the browser (see docs/WebClient-Plan.md).
/// Written as a <see cref="SoloGameFile"/> with the extra fields below beside it.
/// </summary>
/// <param name="CheckpointVersion">Bumped each time the checkpoint is replaced; a request made against an older one is stale.</param>
/// <param name="FinishingPicks">Only when <paramref name="Over"/>: the picks after the checkpoint that ended the game, so its final state can be rebuilt.</param>
/// <param name="Log">What happened up to the checkpoint (the most recent lines only). What happens after it is made again every time the picks are replayed.</param>
/// <param name="LockedPicks">
/// The one thing kept about the action in progress: the picks after the checkpoint that drew power cards (or otherwise flipped them over). The player
/// has seen those cards, so the picks can't be undone: a request that leaves them out is answered as if they were made, and the player sees the same
/// cards again. Without this, Undo would let a player look at both decks, or at several sets of cards, before choosing.
/// </param>
/// <param name="History">The checkpoints before <paramref name="Checkpoint"/>, oldest first (the newest few only): what Rewind goes back to.</param>
public sealed record GameRecord(
	string Id,
	GameConfiguration Config,
	int CheckpointVersion,
	JsonObject Checkpoint,
	bool Over = false,
	string[]? FinishingPicks = null,
	LogLineView[]? Log = null,
	string[]? LockedPicks = null,
	JsonObject[]? History = null
) {

	/// <summary> How many earlier checkpoints are kept for Rewind. </summary>
	public const int MaxHistory = 20;

	/// <summary> This record with <paramref name="next"/> as its checkpoint, and the one it replaces added to the history. </summary>
	public GameRecord WithCheckpoint( JsonObject next )
		=> this with { Checkpoint = next, History = (History ?? []).Append( Checkpoint ).TakeLast( MaxHistory ).ToArray() };

	public JsonObject ToJson() {
		JsonObject json = SoloGameFile.ToJson( Config, (JsonObject)Checkpoint.DeepClone() );
		json["Id"] = Id;
		json["CheckpointVersion"] = CheckpointVersion;
		json["Over"] = Over;
		json["FinishingPicks"] = new JsonArray( [.. (FinishingPicks ?? []).Select( p => (JsonNode)p )] );
		json["LockedPicks"] = new JsonArray( [.. (LockedPicks ?? []).Select( p => (JsonNode)p )] );
		json["History"] = new JsonArray( [.. (History ?? []).Select( h => (JsonNode)h.DeepClone() )] );
		json["Log"] = new JsonArray( [.. (Log ?? []).Select( l => (JsonNode)new JsonArray( l.Kind, l.Text, JsonSerializer.SerializeToNode( l.Move ), JsonSerializer.SerializeToNode( l.Invader ), JsonSerializer.SerializeToNode( l.Notice ) ) )] );
		return json;
	}

	public static GameRecord FromJson( JsonObject json ) => new(
		json["Id"]!.GetValue<string>(),
		GameConfiguration.FromJson( (JsonObject)json["Config"]! ),
		json["CheckpointVersion"]!.GetValue<int>(),
		(JsonObject)json["Game"]!.DeepClone(),
		json["Over"]!.GetValue<bool>(),
		[.. json["FinishingPicks"]!.AsArray().Select( n => n!.GetValue<string>() )],
		// games saved before the log was kept have none
		json["Log"] is JsonArray log ? [.. log.Select( n => n!.AsArray() ).Select( a => new LogLineView( a[0]!.GetValue<string>(), a[1]!.GetValue<string>(),
			a.Count > 2 ? a[2]?.Deserialize<LogMoveView>() : null, a.Count > 3 ? a[3]?.Deserialize<LogInvaderView>() : null, a.Count > 4 ? a[4]?.Deserialize<LogNoticeView>() : null ) )] : [],
		// (games saved before picks were locked have none)
		json["LockedPicks"] is JsonArray locked ? [.. locked.Select( n => n!.GetValue<string>() )] : [],
			// (games saved before rewinding was possible have none)
			json["History"] is JsonArray history ? [.. history.Select( n => (JsonObject)n!.DeepClone() )] : []
		);
}
