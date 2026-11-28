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
		string path = PathOf( id );
		return File.Exists( path ) ? MultiGameRecord.FromJson( JsonNode.Parse( File.ReadAllText( path ) )!.AsObject() ) : null;
	}

	public void Write( MultiGameRecord record ) {
		Directory.CreateDirectory( directory );
		string path = PathOf( record.Id );
		string temp = path + ".tmp"; // a crash mid-write leaves the previous save intact
		File.WriteAllText( temp, record.ToJson().ToJsonString() );
		// On Windows a virus scanner or indexer can briefly hold the file just written, so the replace is denied. Retry.
		for( int attempt = 1; ; ++attempt ) {
			try {
				File.Move( temp, path, overwrite: true );
				return;
			} catch( Exception ex ) when( ex is UnauthorizedAccessException or IOException && attempt < 5 ) {
				Thread.Sleep( 20 * attempt );
			}
		}
	}

	// ids become file names
	static bool IsValidId( string id ) => id.Length is > 0 and <= 32 && id.All( char.IsAsciiLetterOrDigit );

	string PathOf( string id ) => Path.Combine( directory, id + ".json" );
}
