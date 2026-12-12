namespace SpiritIsland;
public class CompoundPresenceTrack : IPresenceTrack {

	public CompoundPresenceTrack( params IPresenceTrack[] parts ) {
		_parts = parts;
		// A part reveals a slot itself when presence is taken from that slot (Track.SourcedTokenAsync), not only through
		// RevealAsync below, so pass on every part's reveal: without this, placing presence never told the spirit (Starlight's
		// Energy and card plays never grew, and its slots' effects never ran). Found by the self-play runner.
		foreach( IPresenceTrack part in parts )
			part.TrackRevealedAsync += OnTrackRevealed;
	}

	readonly IPresenceTrack[] _parts;

	public IEnumerable<Track> RevealOptions => _parts.SelectMany(p=>p.RevealOptions);

	public IEnumerable<Track> ReturnableOptions => _parts.SelectMany(p=>p.ReturnableOptions);

	public IEnumerable<Track> Revealed => _parts.SelectMany(p=>p.Revealed);

	public IReadOnlyCollection<Track> Slots => _parts.SelectMany(p=>p.Slots).ToArray();

	public void AddElementsTo( CountDictionary<Element> elements ) {
		foreach(var part in _parts)
			part.AddElementsTo( elements );
	}

	public async Task<bool> RevealAsync( Track track ){
		foreach(var part in _parts)
			if( await part.RevealAsync( track ) ) return true; // (the part's reveal event is passed on)
		return false;
	}

	async Task OnTrackRevealed( TrackRevealedArgs args ){
		if(TrackRevealedAsync is not null)
			await TrackRevealedAsync( args );
	}

	public event Func<TrackRevealedArgs,Task>? TrackRevealedAsync;

	public bool Return( Track track ) {
		return _parts.Any(part=>part.Return(track));
	}

	#region Memento

	public object Memento {
		get => new MyMemento( this );
		set => ((MyMemento)value).Restore( this );
	}

	protected class MyMemento( CompoundPresenceTrack src ) {
		public void Restore( IPresenceTrack src ) {
			var compound = (CompoundPresenceTrack)src;
			for(int i=0;i<parts.Length;++i)
				compound._parts[i].Memento = parts[i];
		}
		readonly object[] parts = src._parts.Select( s => s.Memento ).ToArray();

	}

	#endregion

	#region Json

	/// <summary> [ part0Json, part1Json, ... ], recursively - which part revealed how much matters, not
	/// just the combined total, so each part restores itself onto the already-constructed instance
	/// (same shape as PresenceTrack.RestoreFromJson) rather than a single combined count. </summary>
	JsonNode IPresenceTrack.ToJson() => new JsonArray( _parts.Select( p => p.ToJson() ).ToArray() );

	void IPresenceTrack.RestoreFromJson( JsonNode json ) {
		var array = (JsonArray)json;
		for( int i = 0; i < _parts.Length; ++i )
			_parts[i].RestoreFromJson( array[i]! );
	}

	#endregion

}