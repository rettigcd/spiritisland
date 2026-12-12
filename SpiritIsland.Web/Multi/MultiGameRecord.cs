using System.Text.Json;
using System.Text.Json.Nodes;
using SpiritIsland.Multiplayer;

namespace SpiritIsland.Web.Multi;

/// <summary> One seat of a multiplayer game: who sits there. The seat's number is its place in the configuration's spirits. </summary>
/// <param name="Token">Secret that the player at this seat sends with every call. Never sent to the other seats.</param>
/// <param name="Name">What the other players see.</param>
/// <param name="ClaimCode">Set while the seat is vacant (its player handed it over): whoever has it can claim the seat. The token is empty then, so no token works.</param>
public sealed record SeatRecord( string Token, string Name, string? ClaimCode = null ) {
	public bool Vacant => ClaimCode is not null;

	public JsonObject ToJson() {
		var json = new JsonObject { ["Token"] = Token, ["Name"] = Name };
		if( ClaimCode is not null ) json["ClaimCode"] = ClaimCode;
		return json;
	}

	public static SeatRecord FromJson( JsonNode json ) => new( json["Token"]!.GetValue<string>(), json["Name"]!.GetValue<string>(), json["ClaimCode"]?.GetValue<string>() );
}

/// <summary>
/// What the server keeps for one multiplayer game: the configuration that rebuilds it, the seats, and the whole saved game
/// (<see cref="MultiplayerGame.Save"/>), which is written after every call that can change it. Written as a
/// <see cref="MultiplayerGameFile"/> with the extra fields beside it.
/// </summary>
/// <param name="Version">The game's version when it was saved (<see cref="MultiplayerGame.Version"/>).</param>
/// <summary> One line of the table's log: what a committed action logged, with the version it made and the seat that did it. </summary>
/// <param name="Kind">For colouring: "phase", "invaders", "fear-blight", "bad", "move", "choice" or "other" (see <see cref="View.LogFilter"/>).</param>
/// <param name="Step">The step the game was in (an Invader-phase line is not the spirit's own, though seat 0 committed it).</param>
public sealed record TableLogLine( int Version, int Seat, string Kind, string Text, string Step = "", View.LogMoveView? Move = null, View.LogInvaderView? Invader = null, View.LogNoticeView? Notice = null ) {
	public JsonNode ToJson() => new JsonArray( Version, Seat, Kind, Text, Step, JsonSerializer.SerializeToNode( Move ), JsonSerializer.SerializeToNode( Invader ), JsonSerializer.SerializeToNode( Notice ) );
	public static TableLogLine FromJson( JsonNode json ) {
		JsonArray a = json.AsArray(); // (lines saved by earlier versions are shorter)
		return new( a[0]!.GetValue<int>(), a[1]!.GetValue<int>(), a[2]!.GetValue<string>(), a[3]!.GetValue<string>(), a.Count > 4 ? a[4]!.GetValue<string>() : "",
			a.Count > 5 ? a[5]?.Deserialize<View.LogMoveView>() : null, a.Count > 6 ? a[6]?.Deserialize<View.LogInvaderView>() : null, a.Count > 7 ? a[7]?.Deserialize<View.LogNoticeView>() : null );
	}
}

public sealed record MultiGameRecord( string Id, GameConfiguration Config, SeatRecord[] Seats, int Version, JsonObject Game, bool Over = false, TableLogLine[]? Log = null, string? OverOutcome = null, string? OverCause = null ) {

	/// <summary> The most lines kept: enough for a whole game, choices included, so a finished game can be read back. </summary>
	public const int MaxLogLines = 3000;


	public JsonObject ToJson() {
		JsonObject json = MultiplayerGameFile.ToJson( Config, (JsonObject)Game.DeepClone() );
		json["Id"] = Id;
		json["Seats"] = new JsonArray( [.. Seats.Select( s => (JsonNode)s.ToJson() )] );
		json["GameVersion"] = Version;
		json["Over"] = Over;
		// (the engine does not save a finished game as finished, so how it ended is kept here)
		if( Over ) { json["OverOutcome"] = OverOutcome; json["OverCause"] = OverCause; }
		json["Log"] = new JsonArray( [.. ( Log ?? [] ).Select( l => l.ToJson() )] );
		return json;
	}

	public static MultiGameRecord FromJson( JsonObject json ) => new(
		json["Id"]!.GetValue<string>(),
		GameConfiguration.FromJson( (JsonObject)json["Config"]! ),
		[.. json["Seats"]!.AsArray().Select( n => SeatRecord.FromJson( n! ) )],
		json["GameVersion"]!.GetValue<int>(),
		(JsonObject)json["Game"]!.DeepClone(),
		json["Over"]!.GetValue<bool>(),
		json["Log"] is JsonArray log ? [.. log.Select( n => TableLogLine.FromJson( n! ) )] : [], // (games saved before the log was kept have none)
		json["OverOutcome"]?.GetValue<string>(), json["OverCause"]?.GetValue<string>() );
}
