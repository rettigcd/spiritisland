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
/// - gather: gather Dahan from lands that aren't about to Ravage, and Invaders from lands that are (or will Build).
/// - minor / major: always draw that type of Power Card.
/// - pick: keep the drawn card that does most for unmet innate tiers (as "elements"); forget the one that does least.
/// - blight: Blight that cascades or is added by choice goes where there is least Blight, then least own presence, Dahan.
/// - adverse: where the player chooses for the Invaders (a blight card's Build, Add Town/City, upgrade), the land they harm
///   least: not about to Ravage, then not about to Build, then without Blight, then fewest Dahan.
/// - order: of the actions to resolve, Gather first, then Push/Move, then other cards and innates, then Damage/Destroy
///   cards (pieces arrive before the damage lands).
/// - aim: the spirit's own "Select space to" damage/destroy/remove/Strife goes where the most invaders are, as for targeting.
/// - energy: in Growth, when the hand has enough cards but too few are affordable this turn, the group gaining most Energy.
/// - etrack: presence comes from the Energy track when that is offered (with "track", "track" wins).
/// - costly: play the most expensive card first (cost as a rough measure of power); with "elements", it breaks ties.
/// - cards: in Growth, when the hand holds no more cards than the spirit plays a turn, a group that gains a Power Card.
/// - keep: never forget one of the spirit's own unique cards while another card could go.
/// - reach: presence goes where it brings the most invaded lands within range 1 of the spirit's presence (before "site").
/// - afford: presence from the card-play track when income already pays for the cards played a turn, else from Energy
///   (overrides track / etrack; written for Vital Strength, whose first card-play slot gains nothing).
/// - dahan3: a power that does more "if target land has at least 3 Dahan" targets such a land first.
/// - defend: Defend and skip-the-Invaders powers target the land about to Ravage with most damage its Defend won't stop.
/// - stack: a power that gathers Dahan targets a sacred site where the most Dahan can come together.
/// - newsite: presence goes where it makes a new sacred site (Vital Strength: Defend 3 there), not onto one.
/// - cycle: Growth alternates between a new land and making it a sacred site. While a land holds exactly 1 presence, the group
///   placing presence at range 0 (Vital Strength's G2: a card and Defend 3 there); otherwise not that group. From the
///   author's Vital Strength win (reviews/vital-strength-human-seed100.md). Wants "newsite" to place onto that land.
/// - dahandmg: a power whose Dahan deal damage per presence (Thunderspeaker's Manifestation) targets where that damage,
///   capped by the Invaders' health there, is largest.
/// - dahanstack: presence goes where Dahan are (up to 3), then onto its own presence (up to 2): the Dahan army it moves with.
/// - bank: in Growth, when a card in hand costs more than the spirit's Energy but no more than Energy, income and the
///   group gaining most Energy, that group (saving up for a costly card; LookaheadPolicy follows it too, not only rollouts).
/// - yes: "Activate Element Threshold?" is always Yes (the search says Yes; River data 2026-12-12: No cost 14.6 points).
/// </summary>
/// With <paramref name="perSpirit"/> ("rules3"), the extras are the spirit's own, from <see cref="SpiritProfiles"/>, plus any given.
public sealed partial class RulesPolicy( int seed, bool threatAware = false, IReadOnlySet<string>? extras = null, bool perSpirit = false ) : IPolicy {

	public static readonly string[] Extras = ["track", "reclaim", "site", "threat", "elements", "gather", "minor", "major", "pick", "blight", "adverse", "aim", "order", "energy", "cards", "costly", "etrack", "keep", "reach", "afford", "dahan3", "defend", "stack", "newsite", "yes", "cycle", "dahandmg", "dahanstack", "impend", "majorif", "bank"];
	IReadOnlySet<string>? _extras = perSpirit ? null : extras ?? new HashSet<string>();
	readonly IReadOnlySet<string> _added = perSpirit ? extras ?? new HashSet<string>() : new HashSet<string>();
	bool Has( string extra ) => _extras!.Contains( extra );

	readonly Random _rnd = new( seed );

	/// <summary>
	/// Ember-Eyed: a second The Behemoth Rises in a turn (Unrelenting Strides) takes away the innate (Slow), so it isn't taken
	/// while the innate is unused and could still come: in Growth and Fast, or in Slow while the innate is on offer. Without
	/// this, search and rules both moved the Incarna twice every turn and never used Smash, Stomp, and Flatten.
	/// </summary>
	public static string[] WithoutCostlyRise( GameState gs, string[] options ) {
		const string Rise = "The Behemoth Rises";
		if( options.Length < 2 || !options.Contains( Rise ) ) return options;
		Spirit spirit = gs.Spirits.Single();
		if( spirit.InnatePowers.Length != 1 || spirit.UsedActions.Count( a => a.Title == Rise ) != 1 ) return options;
		InnatePower innate = spirit.InnatePowers[0];
		if( spirit.InnateWasUsed( innate ) ) return options;
		bool innateMayCome = gs.Phase != Phase.Slow || options.Any( o => o.StartsWith( innate.Title ) );
		return innateMayCome ? [.. options.Where( o => o != Rise )] : options;
	}

	/// <summary>
	/// "Select Presence to place": while a presence can come off a track, not one moved from the board ("SMoA on A7 => A4"),
	/// which reveals nothing. Shifting Memory's search moved one A7 -> A4 two growths running and had no Energy till round 4.
	/// SELFPLAY_KEEP_BOARD_PLACE=1 keeps them.
	/// </summary>
	public static string[] WithoutBoardPlacement( string prompt, string[] options ) {
		if( KeepBoardPlace || !prompt.StartsWith( "Select Presence to place" ) ) return options;
		string[] fromTrack = [.. options.Where( o => !FromBoard().IsMatch( o ) )];
		return fromTrack.Length > 0 ? fromTrack : options;
	}
	static readonly bool KeepBoardPlace = Environment.GetEnvironmentVariable( "SELFPLAY_KEEP_BOARD_PLACE" ) == "1";

	[System.Text.RegularExpressions.GeneratedRegex( @"^\S+ on [A-Za-z]+\d+ => " )]
	private static partial System.Text.RegularExpressions.Regex FromBoard();

	public string Choose( AgentGame game, DecisionSnapshot d ) {
		string[] opts = WithoutBoardPlacement( d.Prompt, WithoutCostlyRise( game.GameState, d.Options ) );
		string[] notDone = [.. opts.Where( o => o != "Done" )];
		if( notDone.Length == 0 ) return opts[0];

		GameState gs = game.GameState;
		ActionScope.Initialize( gs.RootScope ); // board and hand are read through the ambient scope
		_extras ??= SpiritProfiles.For( gs.Spirits.Single().SpiritName ).Union( _added ).ToHashSet();

		if( d.Prompt.StartsWith( "Select Growth" ) ) return Growth( gs, notDone );
		if( Has( "yes" ) && d.Prompt == "Activate Element Threshold?" && notDone.Contains( "Yes" ) ) return "Yes";
		if( d.Prompt.Contains( "Target Space" ) ) return ByCardText( gs, d.Prompt, notDone ) ?? MostInvaders( gs, notDone ) ?? Any( notDone );
		if( threatAware && d.Prompt.StartsWith( "Push" ) ) return SafestPush( gs, notDone ) ?? Any( notDone );
		if( Has( "gather" ) && d.Prompt.StartsWith( "Gather" ) ) return SafestGather( gs, notDone ) ?? Any( notDone );
		if( d.Prompt.StartsWith( "Which type do you wish to draw" ) ) {
			if( Has( "minor" ) && notDone.Contains( "minor" ) ) return "minor";
			if( Has( "major" ) && notDone.Contains( "major" ) ) return "major";
			// "majorif": a major only when this turn's Energy and income reach 4 (Thunderspeaker drew $4-9 majors on $1 a turn,
			// never played one, and forgot a card for each).
			if( Has( "majorif" ) && notDone.Contains( "major" ) && notDone.Contains( "minor" ) ) {
				Spirit s = gs.Spirits.Single();
				return s.Energy + s.EnergyPerTurn >= 4 ? "major" : "minor";
			}
		}
		if( Has( "keep" ) && d.Prompt.StartsWith( "Select power card to forget" )
			&& notDone.Where( o => CardOf( o ) is { } c && c.PowerType != PowerType.Spirit ).ToArray() is { Length: > 0 } notUnique )
			notDone = notUnique;
		if( Has( "pick" ) && d.Prompt.EndsWith( "Power Card" ) && d.Prompt.StartsWith( "Select" ) ) return ByInnates( gs, notDone, best: true ) ?? Any( notDone );
		if( Has( "pick" ) && d.Prompt.StartsWith( "Select power card to forget" ) ) return ByInnates( gs, notDone, best: false ) ?? Any( notDone );
		if( Has( "blight" ) && (d.Prompt.StartsWith( "Cascade blight" ) || d.Prompt.StartsWith( "Select space to Add" ) && d.Prompt.EndsWith( "blight" )) )
			return LeastHarmedByBlight( gs, notDone ) ?? Any( notDone );
		if( Has( "order" ) && d.Prompt.StartsWith( "Select " ) && d.Prompt.EndsWith( " to resolve" ) ) return ResolveOrder( notDone );
		if( Has( "adverse" ) && ForTheInvaders( d.Prompt ) ) return LeastHarmedByInvaders( gs, notDone ) ?? Any( notDone );
		if( Has( "aim" ) && AimsAtInvaders( d.Prompt ) ) return MostInvaders( gs, notDone ) ?? Any( notDone );
		if( d.Prompt.StartsWith( "Select Presence to place" ) ) return PlacePresence( gs, notDone );
		if( d.Prompt.StartsWith( "Damage" ) || d.Prompt.StartsWith( "Destroy" ) ) return WeakestInvader( notDone ) ?? Any( notDone );
		if( Has( "impend" ) && d.Prompt.StartsWith( "Play power card" ) && KeepPlayToImpend( gs, d.Prompt, opts ) is { } impendPlay ) return impendPlay;
		if( Has( "impend" ) && d.Prompt.StartsWith( "Make Impending power card" ) ) return MostCostly( notDone ) ?? Any( notDone );
		if( Has( "impend" ) && d.Prompt.StartsWith( "Add pending energy" ) && notDone.All( o => int.TryParse( o, out _ ) ) ) return notDone.MaxBy( int.Parse )!;
		if( Has( "elements" ) && d.Prompt.StartsWith( "Play power card" ) ) return TowardInnates( gs, notDone ) ?? Any( notDone );
		if( Has( "costly" ) && d.Prompt.StartsWith( "Play power card" ) ) return MostCostly( notDone ) ?? Any( notDone );
		return Any( notDone );
	}

	string Growth( GameState gs, string[] opts ) {
		Spirit spirit = gs.Spirits.Single();
		if( Has( "bank" ) && Bank( gs, opts ) is { } bank ) return bank;
		if( Has( "cycle" ) && spirit.Hand.Count > 1 ) {
			string[] here = [.. opts.Where( o => o.Contains( "Place Presence(0)" ) )];
			if( here.Length > 0 && spirit.Presence.Lands.Any( l => spirit.Presence.CountOn( l ) == 1 ) ) return Any( here );
			if( here.Length > 0 && here.Length < opts.Length ) opts = [.. opts.Where( o => !here.Contains( o ) )];
		}
		bool reclaimNow = spirit.Hand.Count <= 1
			|| Has( "reclaim" ) && spirit.DiscardPile.Count > 0
				&& spirit.Hand.Count( c => c.Cost <= spirit.Energy + spirit.EnergyPerTurn ) < spirit.NumberOfCardsPlayablePerTurn;
		if( reclaimNow && opts.FirstOrDefault( o => o.StartsWith( "Reclaim" ) ) is { } reclaim ) return reclaim;
		int plays = spirit.NumberOfCardsPlayablePerTurn;
		if( Has( "energy" ) && spirit.Hand.Count >= plays
			&& spirit.Hand.Count( c => c.Cost <= spirit.Energy + spirit.EnergyPerTurn ) < plays ) {
			int Energy( string o ) => GainEnergy().Matches( o ).Sum( m => int.Parse( m.Groups[1].Value ) );
			int most = opts.Max( Energy );
			if( most > 0 ) return Any( [.. opts.Where( o => Energy( o ) == most )] );
		}
		if( Has( "cards" ) && spirit.Hand.Count <= plays
			&& opts.Where( o => o.Contains( "Gain Power Card" ) ).ToArray() is { Length: > 0 } gain ) return Any( gain );
		string[] place = [.. opts.Where( o => o.StartsWith( "Place Presence" ) || o.StartsWith( "Add Presence" ) )];
		if( place.Length > 0 ) return Any( place );
		string[] card = [.. opts.Where( o => o.StartsWith( "Gain Power Card" ) )];
		return card.Length > 0 ? Any( card ) : Any( opts );
	}

	/// <summary> "bank": the growth that gains most Energy, when that brings a card in hand that can't be paid for now within reach. </summary>
	/// <summary> SELFPLAY_BANK_MIN (default 1; 3 was no better for Shifting Memory): the cheapest card worth saving up for. </summary>
	static readonly int BankMinCost = int.TryParse( Environment.GetEnvironmentVariable( "SELFPLAY_BANK_MIN" ), out int m ) ? m : 1;
	public static string? Bank( GameState gs, string[] opts ) {
		Spirit spirit = gs.Spirits.Single();
		int Energy( string o ) => GainEnergy().Matches( o ).Sum( m => int.Parse( m.Groups[1].Value ) );
		int most = opts.Length > 0 ? opts.Max( Energy ) : 0;
		if( most <= 0 ) return null;
		int reach = spirit.Energy + spirit.EnergyPerTurn + most;
		if( !spirit.Hand.Any( c => c.Cost >= BankMinCost && c.Cost > spirit.Energy + spirit.EnergyPerTurn && c.Cost <= reach ) ) return null;
		return opts.First( o => Energy( o ) == most );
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

	/// <summary> Targeting by what the card's text asks for ("dahan3", "defend", "stack"); null when no rule applies. </summary>
	string? ByCardText( GameState gs, string prompt, string[] opts ) {
		int colon = prompt.IndexOf( ": Target Space" );
		if( colon <= 0 || Serialization.PowerCardRegistry.Find( prompt[..colon] )?.Instructions is not { } text ) return null;
		var byLabel = gs.Spaces_Existing.ToDictionary( s => s.SpaceSpec.Label );
		var lands = opts.Select( o => (o, s: byLabel.GetValueOrDefault( o )) ).Where( x => x.s is not null ).Select( x => (x.o, s: x.s!) ).ToArray();
		if( lands.Length == 0 ) return null;
		Spirit spirit = gs.Spirits.Single();
		int Invaders( Space s ) => s.Sum( Human.Explorer ) + 2 * s.Sum( Human.Town ) + 3 * s.Sum( Human.City );
		string? Best( Func<Space, int> score ) {
			int best = lands.Max( x => score( x.s ) );
			return Any( [.. lands.Where( x => score( x.s ) == best ).Select( x => x.o )] );
		}
		// "If target land has at least 3 Dahan, ...": a land that has them, then the most Invaders.
		if( Has( "dahan3" ) && text.Contains( "at least 3 Dahan" ) )
			return Best( s => (s.Sum( Human.Dahan ) >= 3 ? 100 : 0) + Invaders( s ) );
		// Defend / skipping the Invaders' actions: the land about to Ravage with the most damage its Defend doesn't stop.
		if( Has( "defend" ) && (text.Contains( "Defend" ) || text.Contains( "skip" )) ) {
			int Unstopped( Space s ) => !Matches( gs.InvaderDeck.Ravage, s ) ? 0
				: Math.Max( 0, s.InvaderTokens().Sum( t => s[t] * t.Attack ) - s.Defend.Count );
			int Score( Space s ) => 10 * Unstopped( s ) + (text.Contains( "Remove 1 Blight" ) ? s.Blight.Count : 0)
				+ (Matches( gs.InvaderDeck.Build, s ) && text.Contains( "skip" ) ? 1 : 0);
			if( lands.Any( x => Score( x.s ) > 0 ) ) return Best( Score );
		}
		// "Each Dahan deals damage equal to the number of your Presence" (Thunderspeaker's Manifestation): the land where that
		// damage, capped by the Invaders' health there, is largest.
		if( Has( "dahandmg" ) && text.Contains( "Each Dahan deals damage equal to the number of your Presence" ) ) {
			int Health( Space s ) => s.InvaderTokens().Sum( t => s[t] * t.RemainingHealth );
			return Best( s => Math.Min( s.Sum( Human.Dahan ) * spirit.Presence.CountOn( s ), Health( s ) ) );
		}
		// Gathering Dahan: into a sacred site (Defend there, and a Dahan stack), where most Dahan can come together.
		if( Has( "stack" ) && text.StartsWith( "Gather" ) && text.Contains( "Dahan" ) ) {
			int up = GatherCount().Match( text ) is { Success: true } m ? int.Parse( m.Groups[1].Value ) : 1;
			int Score( Space s ) => (spirit.Presence.CountOn( s ) >= 2 ? 100 : 0)
				+ 10 * (s.Sum( Human.Dahan ) + Math.Min( up, s.Adjacent.Sum( a => a.Sum( Human.Dahan ) ) )) + Invaders( s );
			return Best( Score );
		}
		return null;
	}

	[GeneratedRegex( @"Gather up to (\d+) Dahan" )]
	private static partial Regex GatherCount();

	/// <summary> Options like "2 cardplay => A7": a track slot and a land. Random unless an extra rule says otherwise. </summary>
	string PlacePresence( GameState gs, string[] opts ) {
		if( Has( "afford" ) && Afford( gs, opts ) is { Length: > 0 } afforded ) opts = afforded;
		else if( Has( "track" ) && opts.Where( IsCardPlay ).ToArray() is { Length: > 0 } cardPlay ) opts = cardPlay;
		else if( Has( "etrack" ) && opts.Where( o => o.Contains( "energy =>" ) ).ToArray() is { Length: > 0 } energy ) opts = energy;
		var byLabel = gs.Spaces_Existing.ToDictionary( s => s.SpaceSpec.Label );
		Space? Land( string o ) => o.LastIndexOf( " => " ) is int i and >= 0 && byLabel.TryGetValue( o[(i + 4)..], out Space? s ) ? s : null;
		Spirit spirit = gs.Spirits.Single();
		var reached = spirit.Presence.Lands.SelectMany( l => l.Adjacent.Append( l ) ).ToHashSet();
		int NewlyReached( Space s ) => s.Adjacent.Append( s ).Count( l => l.HasInvaders() && !reached.Contains( l ) );
		int Score( string o ) => Land( o ) is not { } s ? 0
			: (Has( "reach" ) ? 100 * NewlyReached( s ) : 0)
			+ (Has( "site" ) ? 10 * spirit.Presence.CountOn( s ) : 0)
			+ (Has( "newsite" ) ? NewSite( gs, s ) : 0)
			+ (Has( "dahanstack" ) && s.Sum( Human.Dahan ) > 0 ? 20 * Math.Min( 3, s.Sum( Human.Dahan ) ) + 10 * Math.Min( 2, spirit.Presence.CountOn( s ) ) : 0)
			+ (Has( "threat" ) ? s.Sum( Human.Explorer ) + 2 * s.Sum( Human.Town ) + 3 * s.Sum( Human.City ) : 0);
		int best = opts.Max( Score );
		return Any( [.. opts.Where( o => Score( o ) == best )] );
	}

	/// <summary>
	/// "newsite": a land where one more presence makes a new sacred site (exactly 1 there now) scores most, more where the
	/// Invaders will Ravage or Build next or there are Dahan; a land that already is one scores nothing.
	/// </summary>
	static int NewSite( GameState gs, Space s ) {
		int count = gs.Spirits.Single().Presence.CountOn( s );
		if( count >= 2 ) return 0;
		int bonus = (Matches( gs.InvaderDeck.Ravage, s ) ? 4 : 0) + (Matches( gs.InvaderDeck.Build, s ) ? 2 : 0) + Math.Min( 3, s.Sum( Human.Dahan ) );
		return count == 1 ? 50 + bonus : bonus;
	}

	/// <summary>
	/// "afford": the card-play track when this turn's income already pays for the cards it plays (at the mean cost of the cards
	/// it owns), else the Energy track. Empty when neither track is offered.
	/// </summary>
	static string[] Afford( GameState gs, string[] opts ) {
		Spirit spirit = gs.Spirits.Single();
		PowerCard[] owned = [.. spirit.Hand, .. spirit.DiscardPile, .. spirit.InPlay];
		double cost = owned.Length > 0 ? owned.Average( c => c.Cost ) : 2;
		string[] cardPlay = [.. opts.Where( IsCardPlay )];
		string[] energy = [.. opts.Where( o => o.Contains( "energy =>" ) )];
		bool wantPlays = spirit.EnergyPerTurn >= cost * spirit.NumberOfCardsPlayablePerTurn;
		return wantPlays && cardPlay.Length > 0 ? cardPlay : energy.Length > 0 ? energy : cardPlay;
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

	/// <summary> A card-play track slot: "2 cardplay => A7", and Finder's "+1 Card PLay => A1". </summary>
	static bool IsCardPlay( string option ) => CardPlaySlot().IsMatch( option );

	[GeneratedRegex( @"card ?play", RegexOptions.IgnoreCase )]
	private static partial Regex CardPlaySlot();

	[GeneratedRegex( @" \$(\d+) \(" )]
	private static partial Regex CardCost();

	[GeneratedRegex( @"Gain (\d+) Energy" )]
	private static partial Regex GainEnergy();

	[GeneratedRegex( @"^[ETC]@\d+ on (\S+) => (\S+)$" )]
	private static partial Regex InvaderMove();

	/// <summary> Options like "D@2 on A4 => A5" or "E@1 on A4 => A5": the destination is the target, so only where from matters.
	/// Dahan: from the least threatened land (keep defenders where a Ravage comes). Invaders: from the most threatened. </summary>
	string? SafestGather( GameState gs, string[] opts ) {
		var byLabel = gs.Spaces_Existing.ToDictionary( s => s.SpaceSpec.Label );
		int Threat( string label ) => !byLabel.TryGetValue( label, out Space? s ) ? 0
			: (Matches( gs.InvaderDeck.Ravage, s ) ? 2 : 0) + (Matches( gs.InvaderDeck.Build, s ) ? 1 : 0);
		var moves = opts.Select( o => (o, m: PieceMove().Match( o )) ).Where( x => x.m.Success )
			.Select( x => (x.o, gain: (x.m.Groups[1].Value == "D" ? -1 : 1) * Threat( x.m.Groups[2].Value )) )
			.ToArray();
		if( moves.Length == 0 ) return null;
		int best = moves.Max( x => x.gain );
		return Any( [.. moves.Where( x => x.gain == best ).Select( x => x.o )] );
	}

	[GeneratedRegex( @"^([ETCD])@\d+\S* on (\S+) => (\S+)$" )]
	private static partial Regex PieceMove();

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
	string? TowardInnates( GameState gs, string[] opts ) => ByInnates( gs, opts, best: true );

	/// <summary> Card options ("Title $cost (Speed)"), scored by how much of the unmet innate tiers' missing elements the card fills. </summary>
	string? ByInnates( GameState gs, string[] opts, bool best ) {
		Spirit spirit = gs.Spirits.Single();
		CountDictionary<Element> have = spirit.Elements.Elements;
		var unmet = spirit.InnatePowers.SelectMany( i => i.DrawableOptions ).Select( t => t.Elements )
			.Where( need => need.Any( p => have[p.Key] < p.Value ) ).ToArray();
		int Fills( PowerCard card ) => unmet.Sum( need => need.Sum( p => Math.Min( card.Elements[p.Key], Math.Max( 0, p.Value - have[p.Key] ) ) ) );
		var scored = opts.Select( o => (o, card: o.LastIndexOf( " $" ) is int i and > 0 ? Serialization.PowerCardRegistry.Find( o[..i] ) : null) )
			.Where( x => x.card is not null ).Select( x => (x.o, fills: Fills( x.card! )) ).ToArray();
		if( scored.Length == 0 ) return null;
		int target = best ? scored.Max( x => x.fills ) : scored.Min( x => x.fills );
		string[] ties = [.. scored.Where( x => x.fills == target ).Select( x => x.o )];
		return Has( "costly" ) && best ? MostCostly( ties ) ?? Any( ties ) : Any( ties );
	}

	/// <summary>
	/// "impend" (Dances Up Earthquakes): plays left after the cards played become Impending, so while the hand holds a card
	/// costing 2 or more, the last play is kept for it ("Done"); before that, only cards costing 0-1 are played. Null: no
	/// opinion (no such card in hand).
	/// </summary>
	string? KeepPlayToImpend( GameState gs, string prompt, string[] opts ) {
		if( PlaysLeft().Match( prompt ) is not { Success: true } m ) return null;
		int playsLeft = int.Parse( m.Groups[1].Value );
		Spirit spirit = gs.Spirits.Single();
		if( !spirit.Hand.Any( c => c.Cost >= 2 ) ) return null;
		string[] cheap = [.. opts.Where( o => CardOf( o ) is { Cost: <= 1 } )];
		if( cheap.Length > 0 && playsLeft > 1 ) return (Has( "elements" ) ? TowardInnates( gs, cheap ) : null) ?? Any( cheap );
		return opts.Contains( "Done" ) ? "Done" : null;
	}

	[System.Text.RegularExpressions.GeneratedRegex( @"\(\$-?\d+ / (\d+)\)" )]
	private static partial System.Text.RegularExpressions.Regex PlaysLeft();

	/// <summary> The card an option names ("Title $cost (Speed)"), or null. </summary>
	public static PowerCard? CardOf( string option ) => option.LastIndexOf( " $" ) is int i and > 0 ? Serialization.PowerCardRegistry.Find( option[..i] ) : null;

	/// <summary> Card options ("Title $cost (Speed)"): the most expensive. </summary>
	string? MostCostly( string[] opts ) {
		var costed = opts.Select( o => (o, m: CardCost().Match( o )) ).Where( x => x.m.Success )
			.Select( x => (x.o, cost: int.Parse( x.m.Groups[1].Value )) ).ToArray();
		if( costed.Length == 0 ) return null;
		int most = costed.Max( x => x.cost );
		return Any( [.. costed.Where( x => x.cost == most ).Select( x => x.o )] );
	}

	/// <summary> Options are lands ("A5") or blight moves ("Blight on A4 => A5"): least Blight, then least own presence, then fewest Dahan. </summary>
	string? LeastHarmedByBlight( GameState gs, string[] opts ) {
		var byLabel = gs.Spaces_Existing.ToDictionary( s => s.SpaceSpec.Label );
		Spirit spirit = gs.Spirits.Single();
		Space? Land( string o ) => byLabel.GetValueOrDefault( o.LastIndexOf( " => " ) is int i and >= 0 ? o[(i + 4)..] : o );
		var scored = opts.Select( o => (o, land: Land( o )) ).Where( x => x.land is not null )
			.Select( x => (x.o, harm: 100 * x.land!.Blight.Count + 10 * spirit.Presence.CountOn( x.land ) + x.land.Sum( Human.Dahan )) ).ToArray();
		if( scored.Length == 0 ) return null;
		int least = scored.Min( x => x.harm );
		return Any( [.. scored.Where( x => x.harm == least ).Select( x => x.o )] );
	}

	/// <summary> Prompts where the player places or upgrades Invaders for the island (blight cards, events). </summary>
	public static bool ForTheInvaders( string prompt ) => prompt.StartsWith( "Select space to Build" )
		|| prompt.StartsWith( "Select space to Replace" )
		|| prompt.StartsWith( "Select invader to upgrade" )
		|| prompt.StartsWith( "Select space to Add" ) && InvaderWords().IsMatch( prompt );

	[GeneratedRegex( @"\b(Explorer|Town|City)\b" )]
	private static partial Regex InvaderWords();

	/// <summary> Hurting or removing Invaders, not the spirit's own pieces, Dahan or Blight. </summary>
	public static bool AimsAtInvaders( string prompt ) => prompt.StartsWith( "Select space to" ) && AimWords().IsMatch( prompt );

	[GeneratedRegex( @"(?i)^(?!.*\b(presence|dahan|blight|beast|wilds|disease|badland)).*\b(damage|destroy|remove|strife)\b" )]
	private static partial Regex AimWords();

	/// <summary> Options are lands ("A5") or pieces on them ("T@2 on A4"): the land where more Invaders hurt least. </summary>
	string? LeastHarmedByInvaders( GameState gs, string[] opts ) {
		var byLabel = gs.Spaces_Existing.ToDictionary( s => s.SpaceSpec.Label );
		Space? Land( string o ) => byLabel.GetValueOrDefault( o.LastIndexOf( " on " ) is int i and >= 0 ? o[(i + 4)..] : o );
		var scored = opts.Select( o => (o, land: Land( o )) ).Where( x => x.land is not null )
			.Select( x => (x.o, harm: (Matches( gs.InvaderDeck.Ravage, x.land! ) ? 1000 : 0) + (Matches( gs.InvaderDeck.Build, x.land! ) ? 100 : 0)
				+ (x.land!.Blight.Count > 0 ? 10 : 0) + x.land.Sum( Human.Dahan )) ).ToArray();
		if( scored.Length == 0 ) return null;
		int least = scored.Min( x => x.harm );
		return Any( [.. scored.Where( x => x.harm == least ).Select( x => x.o )] );
	}

	/// <summary> Card options ("Title $cost (Speed)") ranked by their text: Gather 0, Push/Move 1, other 2, Damage/Destroy 3. </summary>
	string ResolveOrder( string[] opts ) {
		static int Rank( string o ) {
			string? text = o.LastIndexOf( " $" ) is int i and > 0 ? Serialization.PowerCardRegistry.Find( o[..i] )?.Instructions : null;
			if( text is null ) return 2;
			if( text.Contains( "Gather", StringComparison.OrdinalIgnoreCase ) ) return 0;
			if( text.Contains( "Push", StringComparison.OrdinalIgnoreCase ) || text.Contains( "Move", StringComparison.OrdinalIgnoreCase ) ) return 1;
			if( text.Contains( "Damage", StringComparison.OrdinalIgnoreCase ) || text.Contains( "Destroy", StringComparison.OrdinalIgnoreCase ) ) return 3;
			return 2;
		}
		int first = opts.Min( Rank );
		return Any( [.. opts.Where( o => Rank( o ) == first )] );
	}

	string Any( string[] opts ) => opts[_rnd.Next( opts.Length )];
}
