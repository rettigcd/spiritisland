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
/// With <paramref name="threatAware"/> ("rules2"), two more, from the face-up Ravage and Build cards:
/// - A land's invaders count triple where the Ravage card matches it, and +2 where the Build card does.
/// - Pushing: move invaders out of lands about to Ravage (or Build) into lands that aren't.
/// Optional extra rules, named after "+" in the policy name (e.g. "rules2+track+reclaim"), each tested on its own first:
/// - track: presence comes from the card-play track when that is offered.
/// - reclaim: reclaim as soon as the hand can't fill this turn's card plays (not only at 1 card).
/// - site: presence goes to a land where the spirit already has presence (sacred sites: range and innate thresholds).
/// - threat: presence goes to the land with the most invaders, weighted as for targeting.
/// - elements: play the card that covers most of what the spirit's unmet innate tiers still lack.
/// </summary>
/// With <paramref name="perSpirit"/> ("rules3"), the extras are the spirit's own, from <see cref="SpiritProfiles"/>.
public sealed partial class RulesPolicy( int seed, bool threatAware = false, IReadOnlySet<string>? extras = null, bool perSpirit = false ) : IPolicy {

	public static readonly string[] Extras = ["track", "reclaim", "site", "threat", "elements"];
	IReadOnlySet<string>? _extras = perSpirit ? null : extras ?? new HashSet<string>();
	bool Has( string extra ) => _extras!.Contains( extra );

	readonly Random _rnd = new( seed );

	public string Choose( AgentGame game, DecisionSnapshot d ) {
		string[] opts = d.Options;
		string[] notDone = [.. opts.Where( o => o != "Done" )];
		if( notDone.Length == 0 ) return opts[0];

		GameState gs = game.GameState;
		ActionScope.Initialize( gs.RootScope ); // board and hand are read through the ambient scope
		_extras ??= SpiritProfiles.For( gs.Spirits.Single().SpiritName );

		if( d.Prompt.StartsWith( "Select Growth" ) ) return Growth( gs, notDone );
		if( d.Prompt.Contains( "Target Space" ) ) return MostInvaders( gs, notDone ) ?? Any( notDone );
		if( threatAware && d.Prompt.StartsWith( "Push" ) ) return SafestPush( gs, notDone ) ?? Any( notDone );
		if( d.Prompt.StartsWith( "Select Presence to place" ) ) return PlacePresence( gs, notDone );
		if( d.Prompt.StartsWith( "Damage" ) || d.Prompt.StartsWith( "Destroy" ) ) return WeakestInvader( notDone ) ?? Any( notDone );
		if( Has( "elements" ) && d.Prompt.StartsWith( "Play power card" ) ) return TowardInnates( gs, notDone ) ?? Any( notDone );
		return Any( notDone );
	}

	string Growth( GameState gs, string[] opts ) {
		Spirit spirit = gs.Spirits.Single();
		bool reclaimNow = spirit.Hand.Count <= 1
			|| Has( "reclaim" ) && spirit.DiscardPile.Count > 0
				&& spirit.Hand.Count( c => c.Cost <= spirit.Energy + spirit.EnergyPerTurn ) < spirit.NumberOfCardsPlayablePerTurn;
		if( reclaimNow && opts.FirstOrDefault( o => o.StartsWith( "Reclaim" ) ) is { } reclaim ) return reclaim;
		string[] place = [.. opts.Where( o => o.StartsWith( "Place Presence" ) || o.StartsWith( "Add Presence" ) )];
		if( place.Length > 0 ) return Any( place );
		string[] card = [.. opts.Where( o => o.StartsWith( "Gain Power Card" ) )];
		return card.Length > 0 ? Any( card ) : Any( opts );
	}

	string? MostInvaders( GameState gs, string[] opts ) {
		var byLabel = gs.Spaces_Existing.ToDictionary( s => s.SpaceSpec.Label );
		int Weight( string label ) {
			if( !byLabel.TryGetValue( label, out Space? s ) ) return -1;
			int w = s.Sum( Human.Explorer ) + 2 * s.Sum( Human.Town ) + 3 * s.Sum( Human.City );
			if( !threatAware || w == 0 ) return w;
			if( Matches( gs.InvaderDeck.Ravage, s ) ) w *= 3;
			if( Matches( gs.InvaderDeck.Build, s ) ) w += 2;
			return w;
		}
		var scored = opts.Select( o => (o, w: Weight( o )) ).Where( x => x.w >= 0 ).ToArray();
		if( scored.Length == 0 ) return null;
		int max = scored.Max( x => x.w );
		return Any( [.. scored.Where( x => x.w == max ).Select( x => x.o )] );
	}

	static bool Matches( InvaderSlot slot, Space s ) => slot.Cards.Any( card => card.MatchesCard( s ) );

	/// <summary> Options like "2 cardplay => A7": a track slot and a land. Random unless an extra rule says otherwise. </summary>
	string PlacePresence( GameState gs, string[] opts ) {
		if( Has( "track" ) && opts.Where( o => o.Contains( "cardplay" ) ).ToArray() is { Length: > 0 } cardPlay ) opts = cardPlay;
		var byLabel = gs.Spaces_Existing.ToDictionary( s => s.SpaceSpec.Label );
		Space? Land( string o ) => o.LastIndexOf( " => " ) is int i and >= 0 && byLabel.TryGetValue( o[(i + 4)..], out Space? s ) ? s : null;
		Spirit spirit = gs.Spirits.Single();
		int Score( string o ) => Land( o ) is not { } s ? 0
			: (Has( "site" ) ? 10 * spirit.Presence.CountOn( s ) : 0)
			+ (Has( "threat" ) ? s.Sum( Human.Explorer ) + 2 * s.Sum( Human.Town ) + 3 * s.Sum( Human.City ) : 0);
		int best = opts.Max( Score );
		return Any( [.. opts.Where( o => Score( o ) == best )] );
	}

	/// <summary> Options like "E@1 on A4 => A5". Higher threat where it is, lower where it goes. </summary>
	string? SafestPush( GameState gs, string[] opts ) {
		var byLabel = gs.Spaces_Existing.ToDictionary( s => s.SpaceSpec.Label );
		int Threat( string label ) => !byLabel.TryGetValue( label, out Space? s ) ? 0
			: (Matches( gs.InvaderDeck.Ravage, s ) ? 2 : 0) + (Matches( gs.InvaderDeck.Build, s ) ? 1 : 0);
		var moves = opts.Select( o => (o, m: InvaderMove().Match( o )) ).Where( x => x.m.Success )
			.Select( x => (x.o, gain: Threat( x.m.Groups[1].Value ) - Threat( x.m.Groups[2].Value )) )
			.ToArray();
		if( moves.Length == 0 ) return null;
		int best = moves.Max( x => x.gain );
		return Any( [.. moves.Where( x => x.gain == best ).Select( x => x.o )] );
	}

	[GeneratedRegex( @"^[ETC]@\d+ on (\S+) => (\S+)$" )]
	private static partial Regex InvaderMove();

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

	/// <summary> Options like "Flash Floods $2 (Fast)": the card whose elements fill most of what unmet innate tiers lack. </summary>
	string? TowardInnates( GameState gs, string[] opts ) {
		Spirit spirit = gs.Spirits.Single();
		CountDictionary<Element> have = spirit.Elements.Elements;
		var unmet = spirit.InnatePowers.SelectMany( i => i.DrawableOptions ).Select( t => t.Elements )
			.Where( need => need.Any( p => have[p.Key] < p.Value ) ).ToArray();
		int Fills( PowerCard card ) => unmet.Sum( need => need.Sum( p => Math.Min( card.Elements[p.Key], Math.Max( 0, p.Value - have[p.Key] ) ) ) );
		var scored = opts.Select( o => (o, card: spirit.Hand.FirstOrDefault( c => o.StartsWith( c.Title + " $" ) )) )
			.Where( x => x.card is not null ).Select( x => (x.o, fills: Fills( x.card! )) ).ToArray();
		if( scored.Length == 0 ) return null;
		int best = scored.Max( x => x.fills );
		return Any( [.. scored.Where( x => x.fills == best ).Select( x => x.o )] );
	}

	string Any( string[] opts ) => opts[_rnd.Next( opts.Length )];
}
