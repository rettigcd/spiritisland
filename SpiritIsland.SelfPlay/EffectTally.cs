namespace SpiritIsland.SelfPlay;

/// <summary>
/// What the spirit's own actions did to the board, measured, not declared (docs/self-play/features.md, section 3): cards are
/// code, so their effects are read off the board. Call <see cref="Observe"/> at every decision of a continuation (and once at
/// the end); the change between two consecutive observations is counted when nothing but the spirit can have acted between
/// them (both in the same round's Growth, Fast or Slow phase, never across the Invader phase).
///
/// A piece that left a land was destroyed or moved; one that arrived elsewhere was moved or added. Per class, what left
/// beyond what arrived was destroyed; the rest moved. Weighted by the land it happened in (the land's state when the
/// change began): a Ravage or Build due there, or an interior land whose Explores can be stopped.
/// </summary>
public sealed class EffectTally {

	public static readonly string[] Names = [
		"expDestroyed", "townDestroyed", "cityDestroyed",   // Invaders gone and not found elsewhere
		"expMoved", "townMoved", "cityMoved",               // Invaders that left one land and arrived in another
		"strLeftRavage", "strLeftBuild", "strLeftInterior", // attack-weighted Invaders that left a land with a Ravage / Build due, an interior land
		"strArrivedRavage", "strArrivedBuild",              // ... that arrived in one (a push into trouble)
		"dahanAdded", "dahanMoved", "dahanLost",
		"defendAdded", "defendOnRavage",
		"gapCut", "blightAddsCut",                          // Ravage damage left after Defend on Ravage lands, down by this much; lands that would blight, down by this many
		"blightRemoved", "blightAdded",
		"presenceAdded",
		"energy", "cards", "fearCards", "fear",
	];

	/// <summary> The summed effect (see <see cref="Names"/>). </summary>
	public double[] Sum { get; } = new double[Names.Length];

	Snap? _last;

	record Snap( int Round, Phase Phase, Dictionary<string, double[]> Lands, int Energy, int Hand, int FearCards, int Fear );

	static readonly Dictionary<string, int> L = LandFeatures.LandNames.Select( ( n, i ) => (n, i) ).ToDictionary( x => x.n, x => x.i );

	/// <summary> Reads the board (through the ambient ActionScope: call ActionScope.Initialize( gs.RootScope ) first). </summary>
	public void Observe( GameState gs ) {
		Spirit spirit = gs.Spirits.First();
		Fear fear = gs.Fear;
		var now = new Snap( gs.RoundNumber, gs.Phase, LandFeatures.Lands( gs ).ToDictionary( l => l.Label, l => l.Values ),
			spirit.Energy, spirit.Hand.Count, fear.ResolvedCardCount + fear.ActivatedCards.Count, fear.EarnedFear );
		if( _last is not null && SpiritOnly( _last, now ) ) Add( _last, now );
		_last = now;
	}

	/// <summary> Only the spirit can have changed the board between these two observations. </summary>
	static bool SpiritOnly( Snap a, Snap b ) => a.Round == b.Round && (a.Phase, b.Phase) is
		(Phase.Growth, Phase.Growth) or (Phase.Growth, Phase.Fast) or (Phase.Fast, Phase.Fast) or (Phase.Slow, Phase.Slow);

	void Add( Snap a, Snap b ) {
		double[] s = Sum;
		int N( string n ) => Array.IndexOf( Names, n );
		double Get( double[] land, string n ) => land[L[n]];
		string[] classes = ["explorers", "towns", "cities"];
		double[] attack = [1, 2, 3];
		double[] left = new double[3], arrived = new double[3];
		double dahanLeft = 0, dahanArrived = 0;
		foreach( var (label, before) in a.Lands ) {
			if( !b.Lands.TryGetValue( label, out double[]? after ) ) continue;
			bool ravage = Get( before, "ravage" ) > 0, build = Get( before, "build" ) > 0, interior = Get( before, "coastal" ) == 0;
			for( int k = 0; k < 3; ++k ) {
				double d = Get( after, classes[k] ) - Get( before, classes[k] );
				if( d < 0 ) {
					left[k] -= d;
					if( ravage ) s[N( "strLeftRavage" )] -= d * attack[k];
					if( build ) s[N( "strLeftBuild" )] -= d * attack[k];
					if( interior ) s[N( "strLeftInterior" )] -= d * attack[k];
				} else if( d > 0 ) {
					arrived[k] += d;
					if( ravage ) s[N( "strArrivedRavage" )] += d * attack[k];
					if( build ) s[N( "strArrivedBuild" )] += d * attack[k];
				}
			}
			double dd = Get( after, "dahan" ) - Get( before, "dahan" );
			if( dd < 0 ) dahanLeft -= dd; else dahanArrived += dd;
			double def = Get( after, "defend" ) - Get( before, "defend" );
			if( def > 0 ) { s[N( "defendAdded" )] += def; if( ravage ) s[N( "defendOnRavage" )] += def; }
			if( ravage ) {
				s[N( "gapCut" )] += Get( before, "gap" ) - Get( after, "gap" );
				s[N( "blightAddsCut" )] += Get( before, "blightAdds" ) - Get( after, "blightAdds" );
			}
			double bl = Get( after, "blight" ) - Get( before, "blight" );
			if( bl < 0 ) s[N( "blightRemoved" )] -= bl; else s[N( "blightAdded" )] += bl;
			double pr = Get( after, "presence" ) - Get( before, "presence" );
			if( pr > 0 ) s[N( "presenceAdded" )] += pr;
		}
		string[] kinds = ["exp", "town", "city"];
		for( int k = 0; k < 3; ++k ) {
			double moved = Math.Min( left[k], arrived[k] );
			s[N( kinds[k] + "Destroyed" )] += left[k] - moved;
			s[N( kinds[k] + "Moved" )] += moved;
		}
		double dahanMoved = Math.Min( dahanLeft, dahanArrived );
		s[N( "dahanMoved" )] += dahanMoved;
		s[N( "dahanAdded" )] += dahanArrived - dahanMoved;
		s[N( "dahanLost" )] += dahanLeft - dahanMoved;
		s[N( "energy" )] += b.Energy - a.Energy;
		s[N( "cards" )] += b.Hand - a.Hand;
		s[N( "fearCards" )] += b.FearCards - a.FearCards;
		s[N( "fear" )] += b.Fear - a.Fear;
	}
}
