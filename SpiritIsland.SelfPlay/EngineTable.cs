using System.Text;
using SpiritIsland.Agent;

namespace SpiritIsland.SelfPlay;

/// <summary>
/// Plan step 9, the static half of the engine study: per spirit, its presence tracks, its starting hand (cost, elements),
/// what playing k cards a turn costs against its energy, and, for each innate tier, the smallest sets of starting cards
/// whose elements reach it (from cards alone; track elements are listed separately). Markdown to the console.
/// </summary>
public static class EngineTable {

	public static int Run( Setup[] setups ) {
		var sb = new StringBuilder();
		foreach( Setup setup in setups ) {
			var game = new AgentGame( new NewGameRequest( setup.Spirit, setup.Board, 1, setup.Adversary, setup.Level ) );
			ActionScope.Initialize( game.GameState.RootScope );
			Describe( game.GameState.Spirits.Single(), sb );
		}
		Console.Write( sb.ToString() );
		return 0;
	}

	static void Describe( Spirit spirit, StringBuilder sb ) {
		sb.AppendLine( $"## {spirit.SpiritName}" ).AppendLine();
		sb.AppendLine( $"- Energy track: {string.Join( " | ", spirit.Presence.Energy.Slots.Select( t => t.Code ) )}" );
		sb.AppendLine( $"- Card-play track: {string.Join( " | ", spirit.Presence.CardPlays.Slots.Select( t => t.Code ) )}" );
		PowerCard[] hand = [.. spirit.Hand];
		sb.AppendLine( $"- Starting hand: {string.Join( "; ", hand.Select( c => $"{c.Title} ${c.Cost} {c.Speed} [{Els( c.Elements )}]" ) )}" );
		int[] costs = [.. hand.Select( c => c.Cost ).Order()];
		sb.AppendLine( $"- Energy to play the k cheapest cards: {string.Join( ", ", Enumerable.Range( 1, costs.Length ).Select( k => $"{k}: {costs.Take( k ).Sum()}" ) )}"
			+ $" (all {costs.Length}: {costs.Sum()}; a turn's income at the start: {spirit.EnergyPerTurn}, plays {spirit.NumberOfCardsPlayablePerTurn})" );

		sb.AppendLine( "- Innate tiers, and the smallest sets of starting cards that reach them:" );
		foreach( InnatePower innate in spirit.InnatePowers ) {
			foreach( var tier in innate.DrawableOptions ) {
				CountDictionary<Element> need = tier.Elements;
				var sets = MinimalSets( hand, need );
				string reach = sets.Count == 0
					? "not from cards alone: short " + Els( Short( hand, need ) )
					: string.Join( " / ", sets.Take( 6 ).Select( s => string.Join( " + ", s.Select( c => c.Title ) ) ) ) + (sets.Count > 6 ? $" (+{sets.Count - 6} more)" : "");
				sb.AppendLine( $"  - {innate.Title} [{Els( need )}]: {reach}" );
			}
		}
		sb.AppendLine();
	}

	/// <summary> Subsets of the hand whose elements meet <paramref name="need"/>, none containing a smaller such subset. Smallest first. </summary>
	static List<PowerCard[]> MinimalSets( PowerCard[] hand, CountDictionary<Element> need ) {
		var found = new List<PowerCard[]>();
		for( int size = 1; size <= hand.Length; ++size )
			foreach( PowerCard[] set in Subsets( hand, size ) )
				if( Meets( set, need ) && !found.Any( f => f.All( set.Contains ) ) )
					found.Add( set );
		return found;
	}

	static IEnumerable<PowerCard[]> Subsets( PowerCard[] all, int size, int start = 0 ) {
		if( size == 0 ) { yield return []; yield break; }
		for( int i = start; i <= all.Length - size; ++i )
			foreach( PowerCard[] rest in Subsets( all, size - 1, i + 1 ) )
				yield return [all[i], .. rest];
	}

	static bool Meets( PowerCard[] set, CountDictionary<Element> need )
		=> need.All( n => set.Sum( c => c.Elements[n.Key] ) >= n.Value );

	static CountDictionary<Element> Short( PowerCard[] hand, CountDictionary<Element> need ) {
		var shortBy = new CountDictionary<Element>();
		foreach( var n in need ) {
			int gap = n.Value - hand.Sum( c => c.Elements[n.Key] );
			if( gap > 0 ) shortBy[n.Key] = gap;
		}
		return shortBy;
	}

	static string Els( CountDictionary<Element> els ) => string.Join( " ", els.Where( e => e.Value > 0 ).Select( e => $"{e.Value} {e.Key.ToString().ToLower()}" ) );
}
