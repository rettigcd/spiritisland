using System.Collections.Concurrent;
using System.Threading.Channels;

namespace SpiritIsland.Web.Multi;

/// <summary>
/// Tells whoever is watching a lobby or a game that it changed (docs/web-multi-player/plan.md, step 6). It carries no game data, only that something
/// changed and a number that goes up: a watcher then asks for its own view, so what each seat may see is decided in one place. A watcher that is
/// slow just sees the newest number (several changes in a row are one message).
/// </summary>
public sealed class ChangeHub {

	/// <summary> Starts watching <paramref name="id"/>. The watcher is told the id's current revision first, so it fetches the state once. Dispose to stop. </summary>
	public Subscription Watch( string id ) {
		var channel = Channel.CreateBounded<long>( new BoundedChannelOptions( 1 ) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true } );
		var watcher = new Watcher( channel );
		lock( _lock ) {
			if( !_watchers.TryGetValue( id, out List<Watcher>? list ) ) _watchers[id] = list = [];
			list.Add( watcher );
			channel.Writer.TryWrite( _revisions.GetValueOrDefault( id ) );
		}
		return new Subscription( channel.Reader, () => {
			lock( _lock ) {
				if( _watchers.TryGetValue( id, out List<Watcher>? list ) && list.Remove( watcher ) && list.Count == 0 )
					_watchers.Remove( id );
			}
			channel.Writer.TryComplete();
		} );
	}

	/// <summary> Something about <paramref name="id"/> changed. </summary>
	public void Publish( string id ) {
		lock( _lock ) {
			long revision = _revisions[id] = _revisions.GetValueOrDefault( id ) + 1;
			if( _watchers.TryGetValue( id, out List<Watcher>? list ) )
				foreach( Watcher watcher in list )
					watcher.Channel.Writer.TryWrite( revision );
		}
	}

	/// <summary> How many are watching <paramref name="id"/> now (a test uses it to wait until a watcher is in place). </summary>
	public int WatcherCount( string id ) { lock( _lock ) return _watchers.TryGetValue( id, out List<Watcher>? list ) ? list.Count : 0; }

	sealed record Watcher( Channel<long> Channel );

	public sealed class Subscription( ChannelReader<long> reader, Action stop ) : IDisposable {
		/// <summary> The revisions to tell the watcher about, newest only. </summary>
		public ChannelReader<long> Reader { get; } = reader;
		public void Dispose() => stop();
	}

	readonly object _lock = new();
	readonly Dictionary<string, List<Watcher>> _watchers = [];
	readonly Dictionary<string, long> _revisions = [];
}
