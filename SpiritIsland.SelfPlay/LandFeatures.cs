namespace SpiritIsland.SelfPlay;

/// <summary>
/// The board described land by land, and the game as a whole, with no card or spirit names in it (docs/self-play/features.md,
/// sections 1 and 2). One vector per land answers "how much does this land need attention, and can I do anything about
/// it?"; the game vector says how much blight matters right now.
///
/// Numbers describe what the Invader phase will do to the land if nothing is done (the face-up Ravage, Build and Explore
/// cards), so they are read at the start of a round, before the spirit acts. A few are estimates, marked as such.
/// Read through the ambient ActionScope (call ActionScope.Initialize( gs.RootScope ) first).
/// </summary>
public static class LandFeatures {

	/// <summary> Names of the per-land numbers, in a fixed order. </summary>
	public static readonly string[] LandNames = [
		"explorers", "towns", "cities", "dahan",
		"ravage", "build", "explore",         // 1.1-1.3: the Invader phase will act here (flags)
		"dmg", "defend", "gap",               // 1.4-1.5: damage the Ravage would deal, Defend present, damage left after Defend
		"dahanLeft",                          // 1.6: Dahan alive after the Ravage (estimate: each lost to 2 damage)
		"dist",                               // 1.8: steps to my nearest presence (0 = presence here; capped at 4); reach proxy
		"presence", "sacred",                 // 1.9: my presence there, sacred site (flag)
		"blight", "blightAdds", "cascade",    // 1.10-1.11: blight here; this Ravage adds blight; it would cascade
		"coastal", "feeders",                 // 1.12-1.13: Explores arrive here regardless; neighbors with a Town or City
		"stoppable",                          // 1.13: interior land whose Explores die with its feeding neighbors
	];

	/// <summary> Names of the whole-game numbers. </summary>
	public static readonly string[] GameNames = [
		"pool", "flipped", "terror", "blightTotal", "spirits", "round", "blightFree"
	];

	/// <summary> One entry per land in play (Oceans left out): its label and the numbers named by <see cref="LandNames"/>. </summary>
	public static List<(string Label, double[] Values)> Lands( GameState gs ) {
		Spirit spirit = gs.Spirits.First();
		Space[] lands = [.. gs.Spaces_Existing.Where( s => !s.SpaceSpec.IsOcean )];
		Dictionary<Space, int> dist = DistanceFrom( [.. spirit.Presence.Lands], 4 );
		bool Matches( InvaderSlot slot, Space s ) => slot.Cards.Any( c => c.MatchesCard( s ) );
		bool Feeds( Space s ) => 0 < s.Sum( Human.Town ) + s.Sum( Human.City );

		var result = new List<(string, double[])>();
		foreach( Space s in lands ) {
			int e = s.Sum( Human.Explorer ), t = s.Sum( Human.Town ), c = s.Sum( Human.City ), d = s.Sum( Human.Dahan );
			int dmg = s.InvaderTokens().Sum( tok => s[tok] * tok.Attack );
			int defend = s.Defend.Count;
			int gap = Math.Max( 0, dmg - defend );
			bool hasInvaders = 0 < e + t + c;
			bool ravage = hasInvaders && Matches( gs.InvaderDeck.Ravage, s );
			bool build = hasInvaders && Matches( gs.InvaderDeck.Build, s );
			bool coastal = s.SpaceSpec.IsCoastal;
			int feeders = s.Adjacent.Count( a => !a.SpaceSpec.IsOcean && Feeds( a ) );
			bool explore = Matches( gs.InvaderDeck.Explore, s ) && (coastal || 0 < feeders);
			int blight = s.Blight.Count;
			bool blightAdds = ravage && 2 <= gap; // same test as LookaheadPolicy.Features
			int presence = spirit.Presence.CountOn( s );
			int dahanLeft = ravage ? Math.Max( 0, d - gap / 2 ) : d;
			result.Add( (s.SpaceSpec.Label, [
				e, t, c, d,
				ravage ? 1 : 0, build ? 1 : 0, explore ? 1 : 0,
				dmg, defend, gap,
				dahanLeft,
				dist.TryGetValue( s, out int steps ) ? steps : 4,
				presence, spirit.Presence.IsSacredSite( s ) ? 1 : 0,
				blight, blightAdds ? 1 : 0, blightAdds && 0 < blight ? 1 : 0,
				coastal ? 1 : 0, feeders,
				!coastal ? 1 : 0,
			] ));
		}
		return result;
	}

	/// <summary>
	/// The whole game: blight left on the card and whether it has flipped (2.1-2.2), the Terror Level (2.4), and what the
	/// early-game allowance of about one blight per player has left (2.3: negative once spent).
	/// </summary>
	public static double[] Game( GameState gs ) {
		int spirits = gs.Spirits.Length;
		double total = gs.Spaces_Existing.Sum( s => s.Blight.Count );
		return [
			gs.BlightCard.BlightCount,
			gs.BlightCard.CardFlipped ? 1 : 0,
			gs.Fear.TerrorLevel,
			total,
			spirits,
			gs.RoundNumber,
			spirits - total, // blightFree: what the allowance has left
		];
	}

	/// <summary> The board as lists of numbers, for writing out beside a decision: { names, lands: [[label, ...values]], game }. </summary>
	public static object Snapshot( GameState gs ) => new {
		lands = Lands( gs ).Select( l => new object[] { l.Label }.Concat( l.Values.Cast<object>() ).ToArray() ).ToArray(),
		game = Game( gs ),
	};

	/// <summary> Steps from the nearest of <paramref name="sources"/> over land adjacency, up to <paramref name="cap"/>. </summary>
	static Dictionary<Space, int> DistanceFrom( IEnumerable<Space> sources, int cap ) {
		var dist = new Dictionary<Space, int>();
		var queue = new Queue<Space>();
		foreach( Space s in sources ) if( dist.TryAdd( s, 0 ) ) queue.Enqueue( s );
		while( queue.Count > 0 ) {
			Space s = queue.Dequeue();
			if( dist[s] >= cap ) continue;
			foreach( Space a in s.Adjacent.Where( a => !a.SpaceSpec.IsOcean ) )
				if( dist.TryAdd( a, dist[s] + 1 ) ) queue.Enqueue( a );
		}
		return dist;
	}
}
