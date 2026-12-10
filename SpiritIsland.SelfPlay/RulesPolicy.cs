using System.Text.RegularExpressions;
using SpiritIsland.Agent;

namespace SpiritIsland.SelfPlay;

/// <summary>
/// A simple rule-based baseline: a fairer yardstick than random for a search to beat. It reads only what a player sees (its
/// own hand and the board) and decides by the prompt and the option text; anything it has no rule for is random.
/// The rules:
/// - Never "Done" while anything else is offered: play every affordable card, resolve every power.
/// - Growth: reclaim when the hand is down to 1 card; otherwise prefer placing presence, then gaining a card.
/// - Choosing a land for a power: the one with the most invaders (weighted: City 3, Town 2, Explorer 1).
/// - Damage or destroy: the invader closest to dying, bigger first among equals.
/// </summary>
public sealed partial class RulesPolicy( int seed ) : IPolicy {

	readonly Random _rnd = new( seed );

	public string Choose( AgentGame game, DecisionSnapshot d ) {
		string[] opts = d.Options;
		string[] notDone = [.. opts.Where( o => o != "Done" )];
		if( notDone.Length == 0 ) return opts[0];

		GameState gs = game.GameState;
		ActionScope.Initialize( gs.RootScope ); // board and hand are read through the ambient scope

		if( d.Prompt.StartsWith( "Select Growth" ) ) return Growth( gs, notDone );
		if( d.Prompt.Contains( "Target Space" ) ) return MostInvaders( gs, notDone ) ?? Any( notDone );
		if( d.Prompt.StartsWith( "Damage" ) || d.Prompt.StartsWith( "Destroy" ) ) return WeakestInvader( notDone ) ?? Any( notDone );
		return Any( notDone );
	}

	string Growth( GameState gs, string[] opts ) {
		Spirit spirit = gs.Spirits.Single();
		if( spirit.Hand.Count <= 1 && opts.FirstOrDefault( o => o.StartsWith( "Reclaim" ) ) is { } reclaim ) return reclaim;
		string[] place = [.. opts.Where( o => o.StartsWith( "Place Presence" ) || o.StartsWith( "Add Presence" ) )];
		if( place.Length > 0 ) return Any( place );
		string[] card = [.. opts.Where( o => o.StartsWith( "Gain Power Card" ) )];
		return card.Length > 0 ? Any( card ) : Any( opts );
	}

	string? MostInvaders( GameState gs, string[] opts ) {
		var byLabel = gs.Spaces_Existing.ToDictionary( s => s.SpaceSpec.Label );
		int Weight( string label ) => byLabel.TryGetValue( label, out Space? s )
			? s.Sum( Human.Explorer ) + 2 * s.Sum( Human.Town ) + 3 * s.Sum( Human.City ) : -1;
		var scored = opts.Select( o => (o, w: Weight( o )) ).Where( x => x.w >= 0 ).ToArray();
		if( scored.Length == 0 ) return null;
		int max = scored.Max( x => x.w );
		return Any( [.. scored.Where( x => x.w == max ).Select( x => x.o )] );
	}

	/// <summary> Options like "T@1 on A4": the invader letter and its remaining health. </summary>
	string? WeakestInvader( string[] opts ) {
		var invaders = opts.Select( o => (o, m: InvaderOption().Match( o )) ).Where( x => x.m.Success )
			.Select( x => (x.o, health: int.Parse( x.m.Groups[2].Value ), size: "ETC".IndexOf( x.m.Groups[1].Value[0] )) )
			.ToArray();
		if( invaders.Length == 0 ) return null;
		return invaders.OrderBy( x => x.health ).ThenByDescending( x => x.size ).First().o;
	}

	[GeneratedRegex( @"^([ETC])@(\d+)" )]
	private static partial Regex InvaderOption();

	string Any( string[] opts ) => opts[_rnd.Next( opts.Length )];
}
