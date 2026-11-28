using System.IO;

namespace SpiritIsland.Multiplayer;

/// <summary>
/// Reads and writes a MultiplayerGame as a single JSON file: the GameConfiguration that rebuilds the starting game (its spirits and boards
/// are the seats), plus <see cref="MultiplayerGame.Save"/>'s state on top of it. The shape of <see cref="SinglePlayer.SoloGameFile"/>, for
/// several spirits.
/// </summary>
public static class MultiplayerGameFile {

	const int FormatVersion = 1;

	public static JsonObject ToJson( GameConfiguration config, MultiplayerGame game ) => ToJson( config, game.Save() );

	public static JsonObject ToJson( GameConfiguration config, JsonObject gameSave ) => new() {
		["Version"] = FormatVersion,
		["Config"] = config.ToJson(),
		["Game"] = gameSave
	};

	/// <summary> Writes to a temp file then moves it over <paramref name="path"/>, so a crash mid-write leaves the previous save intact. </summary>
	public static void Write( string path, GameConfiguration config, JsonObject gameSave ) {
		string temp = path + ".tmp";
		File.WriteAllText( temp, ToJson( config, gameSave ).ToJsonString() );
		File.Move( temp, path, overwrite: true );
	}

	public static (MultiplayerGame Game, GameConfiguration Config) Read( string path, GameBuilder builder )
		=> FromJson( JsonNode.Parse( File.ReadAllText( path ) )!.AsObject(), builder );

	/// <summary>
	/// Rebuilds the game from the saved configuration and loads the saved state onto it. Also calls ActionScope.Initialize on the calling
	/// execution context, so call this from the context that will drive the game.
	/// </summary>
	public static (MultiplayerGame Game, GameConfiguration Config) FromJson( JsonObject json, GameBuilder builder ) {
		int version = json["Version"]!.GetValue<int>();
		if( version != FormatVersion )
			throw new InvalidOperationException( $"Unsupported save file version {version} (expected {FormatVersion})." );

		GameConfiguration config = GameConfiguration.FromJson( (JsonObject)json["Config"]! );
		GameState gameState = builder.BuildGame( config );
		var game = new MultiplayerGame( gameState );
		ActionScope.Initialize( gameState.RootScope );
		game.Load( (JsonObject)json["Game"]! );
		return (game, config);
	}

}
