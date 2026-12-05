using System.Text.Json.Nodes;

namespace SpiritIsland.Web.Multi;

/// <summary> Where multiplayer games are kept. </summary>
public interface IMultiGameFiles {
	string NewId();
	MultiGameRecord? Read( string id );
	void Write( MultiGameRecord record );
}

/// <summary> One JSON file per game in a directory (kept apart from the solo games). </summary>
public sealed class MultiGameFiles( string directory ) : IMultiGameFiles {

	public string NewId() => Guid.NewGuid().ToString( "N" )[..8];

	public MultiGameRecord? Read( string id ) {
		if( !IsValidId( id ) ) return null;
		return SharedFile.ReadAllTextOrNull( PathOf( id ) ) is string text ? MultiGameRecord.FromJson( JsonNode.Parse( text )!.AsObject() ) : null;
	}

	public void Write( MultiGameRecord record ) {
		Directory.CreateDirectory( directory );
		SharedFile.Replace( PathOf( record.Id ), record.ToJson().ToJsonString() );
	}

	// ids become file names
	static bool IsValidId( string id ) => id.Length is > 0 and <= 32 && id.All( char.IsAsciiLetterOrDigit );

	string PathOf( string id ) => Path.Combine( directory, id + ".json" );
}
