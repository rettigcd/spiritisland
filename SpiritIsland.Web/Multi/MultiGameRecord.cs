using System.Text.Json.Nodes;
using SpiritIsland.Multiplayer;

namespace SpiritIsland.Web.Multi;

/// <summary> One seat of a multiplayer game: who sits there. The seat's number is its place in the configuration's spirits. </summary>
/// <param name="Token">Secret that the player at this seat sends with every call. Never sent to the other seats.</param>
/// <param name="Name">What the other players see.</param>
public sealed record SeatRecord( string Token, string Name ) {
	public JsonObject ToJson() => new() { ["Token"] = Token, ["Name"] = Name };
	public static SeatRecord FromJson( JsonNode json ) => new( json["Token"]!.GetValue<string>(), json["Name"]!.GetValue<string>() );
}

/// <summary>
/// What the server keeps for one multiplayer game: the configuration that rebuilds it, the seats, and the whole saved game
/// (<see cref="MultiplayerGame.Save"/>), which is written after every call that can change it. Written as a
/// <see cref="MultiplayerGameFile"/> with the extra fields beside it.
/// </summary>
/// <param name="Version">The game's version when it was saved (<see cref="MultiplayerGame.Version"/>).</param>
public sealed record MultiGameRecord( string Id, GameConfiguration Config, SeatRecord[] Seats, int Version, JsonObject Game, bool Over = false ) {

	public JsonObject ToJson() {
		JsonObject json = MultiplayerGameFile.ToJson( Config, (JsonObject)Game.DeepClone() );
		json["Id"] = Id;
		json["Seats"] = new JsonArray( [.. Seats.Select( s => (JsonNode)s.ToJson() )] );
		json["GameVersion"] = Version;
		json["Over"] = Over;
		return json;
	}

	public static MultiGameRecord FromJson( JsonObject json ) => new(
		json["Id"]!.GetValue<string>(),
		GameConfiguration.FromJson( (JsonObject)json["Config"]! ),
		[.. json["Seats"]!.AsArray().Select( n => SeatRecord.FromJson( n! ) )],
		json["GameVersion"]!.GetValue<int>(),
		(JsonObject)json["Game"]!.DeepClone(),
		json["Over"]!.GetValue<bool>() );
}
