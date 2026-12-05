using System.Collections.Concurrent;

namespace SpiritIsland.Web.Multi;

/// <summary>
/// A file that one request may read while another saves it. Not every reader holds the game's lock (the check of a seat's token, the event
/// streams), and Windows refuses to replace a file that is open, or to open one being replaced. So reads and saves of a file take turns.
/// </summary>
static class SharedFile {

	/// <returns> The file's text, or null if there is no such file. </returns>
	public static string? ReadAllTextOrNull( string path ) {
		lock( LockFor( path ) )
			return File.Exists( path ) ? File.ReadAllText( path ) : null;
	}

	/// <summary> Writes a new file and moves it over the old one, so a crash mid-write leaves the previous save intact. </summary>
	public static void Replace( string path, string text ) {
		lock( LockFor( path ) ) {
			string temp = path + ".tmp";
			File.WriteAllText( temp, text );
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
	}

	static object LockFor( string path ) => _locks.GetOrAdd( Path.GetFullPath( path ), _ => new object() );

	static readonly ConcurrentDictionary<string, object> _locks = new( StringComparer.OrdinalIgnoreCase );
}
