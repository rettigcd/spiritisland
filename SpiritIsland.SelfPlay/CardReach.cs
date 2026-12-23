namespace SpiritIsland.SelfPlay;

/// <summary>
/// Which lands a card in hand could target right now, and what is there (docs/self-play/features.md, 1.8 and 5.1): the cut
/// between "this card is good" and "this card can reach something that needs it". Built from the engine's own list of a
/// card's targets (<see cref="PowerCard.GetTargetSpaceOptions"/>) and the per-land features, so no card or spirit is named.
/// Cards that cannot say where they could target without asking something first are left at "cannot preview".
/// Read through the ambient ActionScope.
/// </summary>
public static class CardReach {

	public static readonly string[] Names = [
		"preview",    // 1 when the engine could list the card's targets
		"targets",    // lands (or spirits) it could target
		"urgent",     // ... with a Ravage or Build due there
		"ravage", "build",
		"blightAdds", // ... where the Ravage would add blight
		"invaded",    // ... with Invaders
		"strSum",     // attack-weighted Invaders over all targets
		"maxStr",     // ... at the best single target
		"urgentStr",  // ... at the best target with a Ravage or Build due
		"maxGap",     // the biggest Ravage damage left after Defend over targets with a Ravage due
		"interior",   // targets that are interior (Explores there can be stopped) and invaded
		"dahan",      // Dahan over all targets
	];

	/// <summary> The numbers for one card, by <see cref="Names"/>; all zeros (preview 0) if it cannot say. </summary>
	public static double[] Of( PowerCard card, Spirit spirit, Dictionary<string, double[]> landValues ) {
		double[] v = new double[Names.Length];
		if( !card.CanPreviewTargets ) return v;
		if( card.GetTargetSpirits( spirit ) is { } spirits ) { v[0] = 1; v[1] = spirits.Length; return v; }
		Task<Space[]?> task = card.GetTargetSpaceOptions( spirit );
		if( !task.Wait( 2000 ) || task.Result is not { } spaces ) return v; // asked something: leave it
		v[0] = 1; v[1] = spaces.Length;
		int L( string n ) => Array.IndexOf( LandFeatures.LandNames, n );
		foreach( Space s in spaces ) {
			if( !landValues.TryGetValue( s.SpaceSpec.Label, out double[]? l ) ) continue;
			bool ravage = 0 < l[L( "ravage" )], build = 0 < l[L( "build" )];
			double str = l[L( "dmg" )];
			if( ravage || build ) { v[2]++; v[9] = Math.Max( v[9], str ); }
			if( ravage ) { v[3]++; v[10] = Math.Max( v[10], l[L( "gap" )] ); }
			if( build ) v[4]++;
			if( 0 < l[L( "blightAdds" )] ) v[5]++;
			if( 0 < str ) { v[6]++; if( 0 == l[L( "coastal" )] ) v[11]++; }
			v[7] += str; v[8] = Math.Max( v[8], str );
			v[12] += l[L( "dahan" )];
		}
		return v;
	}

	/// <summary> Per card title, for the cards in hand and in play. </summary>
	public static Dictionary<string, double[]> ForHand( GameState gs ) {
		Spirit spirit = gs.Spirits.First();
		var land = LandFeatures.Lands( gs ).ToDictionary( l => l.Label, l => l.Values );
		return spirit.Hand.Concat( spirit.InPlay ).GroupBy( c => c.Title ).ToDictionary( g => g.Key, g => Of( g.First(), spirit, land ) );
	}
}
