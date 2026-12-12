namespace SpiritIsland;

/// <summary>
/// Allows adding 1 or more Sync or Async
/// </summary>
public sealed class AsyncEvent<T> : IHaveMemento {

	public Guid Add( Func<T, Task> action ) {
		Guid key = Guid.NewGuid();
		this._handlers.Add( key, action );
		return key;
	}

	public Guid Add( Action<T> action ) {
		return this.Add( ( args ) => { action( args ); return Task.CompletedTask; } );
	}

	/// <summary>
	/// Runs each handler once. A handler may add or remove handlers (e.g. an end-of-action effect that destroys presence,
	/// which registers its own end-of-action check): ones added meanwhile run too, ones removed before their turn don't.
	/// </summary>
	public async Task InvokeAsync( T t ) {
		var invoked = new HashSet<Guid>();
		while( true ) {
			KeyValuePair<Guid, Func<T, Task>> next = _handlers.FirstOrDefault( pair => !invoked.Contains( pair.Key ) );
			if( next.Value is null ) break;
			invoked.Add( next.Key );
			await next.Value( t );
		}
	}

	public void Remove( Guid guid ) => _handlers.Remove( guid );

	public void Clear() => _handlers.Clear();

	public bool HasHandlers => 0 < _handlers.Count;

	readonly Dictionary<Guid, Func<T, Task>> _handlers = [];

	#region Memento

	object IHaveMemento.Memento {
		get => new MyMemento( this );
		set => ((MyMemento)value).Restore( this );
	}

	class MyMemento( AsyncEvent<T> _src ) {
		public void Restore( AsyncEvent<T> src ) {
			src._handlers.Clear();
			foreach(var pair in handlers)
				src._handlers.Add(pair.Key,pair.Value);
		}
		readonly Dictionary<Guid, Func<T, Task>> handlers = new Dictionary<Guid, Func<T, Task>>( _src._handlers );
	}

	#endregion

}