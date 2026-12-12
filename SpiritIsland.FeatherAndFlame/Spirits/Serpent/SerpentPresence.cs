namespace SpiritIsland.FeatherAndFlame;

public class SerpentPresence : SpiritPresence {


	// The Earth slot both tracks share: the real one on the Energy track, a stand-in on the Card-play track.
	// Both are this game's own: a static stand-in kept every game's tracks alive through its event (self-play: Serpent
	// look:64 workers passed 4 GB in seconds), and Track.EarthEnergy makes a new Track each time, so comparing a revealed
	// track against it was never true.
	readonly Track _earthEnergy;
	readonly Track _fakeEarth;

	public SerpentPresence( Spirit spirit ) : this( spirit, Track.EarthEnergy, new Track( "earth energy" ) { Icon = new IconDescriptor { Text = "X" } } ) { }

	SerpentPresence( Spirit spirit, Track earthEnergy, Track fakeEarth ):base(spirit,
		new PresenceTrack( Track.Energy1, Track.FireEnergy, Track.AnyEnergy, Track.Reclaim1Energy, earthEnergy, Track.Energy6, Track.AnyEnergy, Track.MkEnergy(12) ),
		new PresenceTrack( Track.Card1,   Track.MkCard(Element.Moon), Track.Card2, Track.MkCard( Element.Water ), fakeEarth, Track.Card4,   Track.Card5Reclaim1 )
	){
		_earthEnergy = earthEnergy;
		_fakeEarth = fakeEarth;
		Energy.TrackRevealedAsync += Energy_TrackRevealed;
	}

	async Task Energy_TrackRevealed( TrackRevealedArgs obj ) {
		if( obj.Track == _earthEnergy )
			await CardPlays.RevealAsync(_fakeEarth);
	}

	public override IEnumerable<ITokenLocation> RevealOptions() {
		if(MaxPresenceOnBoard == TotalOnIsland() ) yield break;

		Track? energyNext = Energy.RevealOptions.FirstOrDefault();
		if( energyNext != null && (energyNext != _earthEnergy || CardPlays.Revealed.Count() == 4 ) )
			yield return new TrackPresence(energyNext,Token);

		Track? cardNext = CardPlays.RevealOptions.FirstOrDefault();
		if( cardNext != null && cardNext != _fakeEarth )  // don't let them select the fake earth
			yield return new TrackPresence(cardNext,Token);

	}

	public List<Spirit> AbsorbedPresences = []; // don't let it grow past 6

	public int MaxPresenceOnBoard => new int[]{5,7,8,10,11,12,13 }[AbsorbedPresences.Count];

	protected override object? CustomMementoValue {
		get => AbsorbedPresences.ToArray();
		set { AbsorbedPresences.SetItems( (Spirit[]?)value! ); }
	}

	/// <summary> Each absorbed Spirit resolves by index, same pattern used everywhere else a Spirit
	/// reference needs to round-trip (e.g. EntwinedPower). </summary>
	protected override JsonNode? CustomStateToJson( ISerializationContext ctx )
		=> new JsonArray( AbsorbedPresences.Select( s => (JsonNode)ctx.IndexOf( s ) ).ToArray() );

	protected override void RestoreCustomStateFromJson( JsonNode? json, ISerializationContext ctx )
		=> AbsorbedPresences.SetItems( ( (JsonArray)json! ).Select( n => ctx.SpiritAt( n!.GetValue<int>() ) ).ToArray() );

}