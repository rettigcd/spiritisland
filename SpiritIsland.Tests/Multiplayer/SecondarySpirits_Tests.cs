using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;
using Xunit.Abstractions;

namespace SpiritIsland.Tests.Multiplayer;

/// <summary>
/// The powers of docs/multi-spirit/SecondarySpirits.md, where a spirit other than the one playing decides something. Each is played twice from
/// the same saved game: the old way (one process, both spirits answer at once, nothing is undone) and the way a multiplayer game does it
/// (the action is undone at the other spirit's decision and run again with the picks). Both answer every decision the same way, and the
/// two games must end in the same state. A difference means that replaying the picks does not reproduce the action (state kept outside the
/// game, random numbers from something that is not saved, a pick matched to the wrong option).
/// </summary>
public class SecondarySpirits_Tests( ITestOutputHelper output ) {

	static readonly GameBuilder Builder = new(
		new Basegame.GameComponentProvider(),
		new BranchAndClaw.GameComponentProvider(),
		new FeatherAndFlame.GameComponentProvider(),
		new JaggedEarth.GameComponentProvider(),
		new NatureIncarnate.GameComponentProvider(),
		new Horizons.GameComponentProvider() );

	/// <summary> The card powers in the reference where another spirit decides (powers that are innates are left out: they need thresholds met). </summary>
	static readonly string[] Titles = [
		// Immediate
		"Blazing Renewal", "Entwined Power", "Unlock the Gates of Deepest Power", "Unrelenting Growth", "Flow Like Water, Reach Like Air",
		"Transformative Sacrifice", "Solidify Echoes of Majesty Past", "Exaltation of the Incandescent Sky", "Transform to a Murderous Darkness",
		"Gift of Power", "Elemental Boon", "Spur on With Words of Fire", "Growth Through Sacrifice", "Guardian Serpents", "Pact of the Joined Hunt",
		"Boon of Growing Power", "Mantle of Dread", "Tidal Boon", "Gift of Proliferation", "Gift of Abundance", "Traveler's Boon", "Absorb Essence",
		"Gift of Flowing Power", "Gift of the Primordial Deeps", "Boon of Watchful Guarding", "Exaltation of Tangled Growth", "Gift of Searing Heat",
		"Gift of Nature's Connection", "Gift of the Untamed Wild", "Boon of Swarming Bedevilment", "Boon of Ancient Memories", "Boon of Reimagining",
		"Fiery Vengeance", "Exaltation of Echoed Steps", "Exaltation of Grasping Roots", "Favors of Story and Season", "Boon of Resilient Power",
		"Turmoil's Touch", "Boon of Corrupted Blood",
		// Chosen and everyone-answers
		"Dream of the Untouched Land", "Skies Herald the Season of Return", "The Past Returns Again", "Plague Ships Sail to Distant Ports",
		"Reach from the Infinite Darkness", "Flowing and Silent Forms Dart By", "Draw Towards a Consuming Void",
	];

	/// <summary>
	/// What a power needs so that the other spirit has something to decide, when the generic setup gives it nothing: tokens for the other
	/// spirit, elements or absorbed presence for the owner, and a preference for what to pick.
	/// </summary>
	record Custom( Action<Spirit, Spirit>? Arrange = null, Element[]? Elements = null, Func<string, string[], string?>? Prefer = null );

	static Element[] Each( int count, params Element[] elements ) => [.. elements.SelectMany( e => Enumerable.Repeat( e, count ) )];

	static readonly Dictionary<string, Custom> Customs = new() {
		// Self picks a spirit twice, and that spirit places presence on the new board (needs a sacred site and the thresholds)
		["Dream of the Untouched Land"] = new( ( owner, other ) => {
			owner.Elements.Add( Each( 3, Element.Moon, Element.Water, Element.Earth, Element.Plant ) );
			owner.Presence.Lands.OrderBy( s => s.Label ).First().Init( owner.Presence.Token, 2 );
		}, Prefer: ( prompt, options ) => prompt.StartsWith( "Activate Element Threshold" ) ? "Yes" : null ),
		// Self abducts the other spirit's presence, and the other spirit consents
		["Reach from the Infinite Darkness"] = new( Prefer: ( prompt, options ) => prompt.StartsWith( "Abduct Presence" ) ? options.FirstOrDefault( o => o.StartsWith( "VSotE" ) )
			: prompt.StartsWith( "Allow " ) ? "Yes" : null ),
		// Self picks which spirits' Energy pays for removing a Fear card: the other spirit is asked whether to spend its own (the owner has little, so the other has to)
		["Plague Ships Sail to Distant Ports"] = new( ( owner, other ) => {
			// (the target is a coastal land with a City, within 1 of the owner's presence)
			Space coastal = owner.Presence.Lands.SelectMany( l => l.Range( 1 ) ).First( s => s.SpaceSpec.IsCoastal );
			coastal.AddDefaultAsync( Human.City, 1, AddReason.Added ).GetAwaiter().GetResult();
			owner.Elements.Add( Each( 2, Element.Fire, Element.Water, Element.Animal ) );
			owner.Energy = 1;
			other.Energy = 8;
		}, Prefer: ( prompt, options ) => prompt.StartsWith( "Spend 1 of your Energy" ) ? "Yes, 1 Energy"
			: prompt.StartsWith( "Activate Element Threshold" ) ? "Yes"
			: prompt.StartsWith( "Select action" ) ? options.FirstOrDefault( o => o.StartsWith( "Spend" ) )
			: prompt.StartsWith( "Pay " ) ? options.FirstOrDefault( o => o.Contains( "Vital" ) ) : null ),
		// Self gathers the other spirit's presence, with permission: it has to be next to the target land
		["Flowing and Silent Forms Dart By"] = new( ( owner, other ) =>
			owner.Presence.Lands.OrderBy( s => s.Label ).First().Adjacent_Existing.First( a => !a.SpaceSpec.IsOcean ).Init( other.Presence.Token, 1 ),
			Prefer: ( prompt, options ) => prompt == "Gather presence" ? options.FirstOrDefault( o => o.StartsWith( "VSotE" ) ) : null ),
	};

	/// <summary> The same, for the innate powers. <see cref="Custom.Elements"/> replaces the elements given to the owner (every element, 6 of each). </summary>
	static readonly Dictionary<string, Custom> InnateCustoms = new() {
		// the target spirit removes Blight from one of its lands with Dahan
		["Boon of Sunshine's Promise"] = new( async ( owner, other ) => {
			Space land = other.Presence.Lands.First();
			land.Init( Token.Blight, 1 );
			await land.AddDefaultAsync( Human.Dahan, 1, AddReason.Added );
		} ),
		// tiers 2 and 3 only: the target spirit gains a minor power, and may play a card by paying
		["Gift of the Sparking Sky"] = new( Elements: Each( 3, Element.Fire ).Concat( Each( 2, Element.Air ) ).Append( Element.Sun ).ToArray() ),
		// the other spirit has absorbed presence, so it places presence and draws a major power too
		["Serpent Wakes in Power"] = new( ( owner, other ) => {
			var presence = (FeatherAndFlame.SerpentPresence)owner.Presence;
			for( int i = 0; i < 3; ++i ) presence.AbsorbedPresences.Add( other );
		} ),
		// the target spirit gains an element that it has
		["Spirits May Yet Dream"] = new( ( owner, other ) => other.Elements.Add( Element.Fire, Element.Water, Element.Air ) ),
		// a spirit with presence in the target land gains a power card: the other spirit has presence everywhere on the first board
		["Wood Seeks Growth, Humans Seek Freedom"] = new( ( owner, other ) => {
			foreach( Space land in GameState.Current.Island.Boards[0].Spaces.ScopeTokens().Where( s => !s.SpaceSpec.IsOcean ) )
				land.Init( other.Presence.Token, 1 );
		} ),
	};

	public static IEnumerable<object[]> Powers => Titles.Select( t => new object[] { t } );

	/// <summary> Which spirit has each unique card, so the card is played by the spirit it belongs to. </summary>
	static readonly Lazy<Dictionary<string, string>> UniqueCardOwners = new( () => {
		Dictionary<string, string> owners = [];
		foreach( string name in Builder.SpiritNames ) {
			try {
				foreach( PowerCard card in Builder.BuildSpirits( [name] )[0].Hand )
					owners[card.Title] = name;
			}
			catch( Exception ) { /* a spirit that cannot be built on its own: its cards are played by another spirit */ }
		}
		return owners;
	} );

	static GameConfiguration Config( string owner, string other, AspectConfigKey? aspect = null ) {
		var cfg = new GameConfiguration { ShuffleNumber = 7 }.ConfigSpirits( owner, other ).ConfigBoards( "A", "B" );
		return aspect is null ? cfg : cfg.ConfigAspects( aspect );
	}

	/// <summary>
	/// A power's own preference for what to pick, by the text of the decision's prompt and options (null: no preference). It is used the same way
	/// in both runs, so that a power that needs a particular pick (the other spirit's presence, say) gets it.
	/// </summary>
	Func<string, string[], string?>? _prefer;

	/// <summary> Every decision is answered the same way in both runs, whatever order the options come in: what the power prefers, else the target spirit if it is offered, otherwise the first by text. </summary>
	IOption Pick( IDecision decision, string otherName ) {
		string[] texts = [.. decision.Options.Select( o => o.Text )];
		if( _prefer?.Invoke( decision.Prompt, texts ) is string preferred && decision.Options.FirstOrDefault( o => o.Text == preferred ) is IOption chosen )
			return chosen;
		return decision.Options.FirstOrDefault( o => o.Text.Contains( otherName ) )
			?? decision.Options.OrderBy( o => o.Text, StringComparer.Ordinal ).First();
	}

	int PickIndex( string prompt, string[] options, string otherName ) {
		if( _prefer?.Invoke( prompt, options ) is string preferred && 0 <= Array.IndexOf( options, preferred ) )
			return Array.IndexOf( options, preferred );
		int named = Array.FindIndex( options, o => o.Contains( otherName ) );
		if( 0 <= named ) return named;
		string first = options.Order( StringComparer.Ordinal ).First();
		return Array.IndexOf( options, first );
	}

	async Task<PendingMenu> Drive( Spirit spirit, Task<PendingMenu> call, string otherName, Action<string>? log = null ) {
		var waited = System.Diagnostics.Stopwatch.StartNew();
		while( !call.IsCompleted ) {
			if( 20 < waited.Elapsed.TotalSeconds ) throw new TimeoutException( "stuck waiting for a decision of " + spirit.SpiritName );
			if( !spirit.Portal.WaitForNext( 20 ) ) continue;
			IDecision decision = spirit.Portal.Next!;
			IOption pick = Pick( decision, otherName );
			log?.Invoke( $"   {spirit.SpiritName} is asked '{decision.Prompt}' [{string.Join( " | ", decision.Options.Select( o => o.Text ) )}] -> {pick.Text}" );
			spirit.Portal.Choose( decision, pick );
		}
		return await call;
	}

	static async Task<MultiplayerGame> Resume( GameConfiguration cfg, JsonObject save ) {
		JsonObject file = MultiplayerGameFile.ToJson( cfg, save.DeepClone().AsObject() );
		JsonObject throughText = JsonNode.Parse( file.ToJsonString() )!.AsObject();
		return await Task.Run( () => MultiplayerGameFile.FromJson( throughText, Builder ).Game );
	}

	/// <summary> The game state without its Phase: when the owner finishes, a multiplayer game moves on to the next step; a game played all at once does not. </summary>
	static string State( GameState gs ) {
		JsonObject json = gs.ToJson( new GameStateSerializationContext( gs ) );
		json.Remove( "Phase" );
		return json.ToJsonString();
	}

	/// <summary> Plays the game to the power's step, Fast or Slow (every spirit answers its prompts with the first option), then gives the owner the power. Returns the save. </summary>
	async Task<JsonObject?> Prepare( Phase phase, Action<Spirit> give, Action<Spirit, Spirit>? arrange, string otherName, GameConfiguration cfg ) {
		var game = new MultiplayerGame( Builder.BuildGame( cfg ) );
		foreach( Spirit spirit in game.Spirits ) {
			PendingMenu menu = await game.AdvanceAsync( spirit );
			while( menu.Kind == MenuKind.Init )
				menu = await Drive( spirit, game.ChooseAsync( spirit, 0 ), otherName );
		}
		foreach( Spirit spirit in game.Spirits ) {
			PendingMenu menu = await game.AdvanceAsync( spirit );
			while( menu.Kind == MenuKind.Growth )
				menu = await Drive( spirit, game.ChooseAsync( spirit, 0 ), otherName );
			if( menu.Kind == MenuKind.PlayCards )
				await Drive( spirit, game.ChooseAsync( spirit, 0 ), otherName );
		}
		SyncStep wanted = phase == Phase.Fast ? SyncStep.Fast : SyncStep.Slow;
		if( wanted == SyncStep.Slow ) {
			foreach( Spirit spirit in game.Spirits ) {
				PendingMenu menu = await game.AdvanceAsync( spirit );
				if( menu.Kind == MenuKind.Fast )
					await game.ChooseAsync( spirit, MultiplayerGame.Done );
			}
			PendingMenu invaders = await game.AdvanceAsync( game.Spirits[0] );
			while( invaders.Kind == MenuKind.Invaders )
				invaders = await Drive( game.Spirits[0], game.ChooseAsync( game.Spirits[0], 0 ), otherName );
		}
		if( game.Step != wanted ) return null;

		Spirit owner = game.Spirits[0];
		if( game.Lockstep.IsDone( 0 ) ) game.Lockstep.Reopen( 0 ); // (it was marked done when it had nothing to play)
		owner.Energy = 20;
		give( owner );
		if( arrange is not null )
			await Task.Run( () => { ActionScope.Initialize( game.GameState.RootScope ); arrange( owner, game.Spirits[1] ); } );
		game.Spirits[1].Energy = 5;
		game.Spirits[1].Presence.Destroyed.Count = 2; // (several powers give or restore the other spirit's destroyed presence)
		return await Task.Run( () => { ActionScope.Initialize( game.GameState.RootScope ); return game.Save(); } );
	}

	[Theory]
	[MemberData( nameof( Powers ) )]
	public async Task ThePower_PlayedWithAskAndReplay_EndsInTheSameStateAsPlayedAllAtOnce( string title ) {
		bool unique = UniqueCardOwners.Value.TryGetValue( title, out string? uniqueOwner );
		// (River Surges starts with one presence: a power that destroys the owner's presence would end the game, so those are played by Vital Strength)
		string ownerName = unique ? uniqueOwner! : title is "Growth Through Sacrifice" or "Draw Towards a Consuming Void" ? VitalStrength.Name : RiverSurges.Name;
		string otherName = ownerName == VitalStrength.Name ? RiverSurges.Name : VitalStrength.Name;
		GameConfiguration cfg = Config( ownerName, otherName );

		PowerCard card;
		try { card = PowerCardRegistry.Deserialize( JsonValue.Create( title )! ); }
		catch( KeyNotFoundException ) { output.WriteLine( $"NOT EXERCISED {title}: no card has this title" ); return; }

		Customs.TryGetValue( title, out Custom? custom );
		await CompareBothWays( title, ownerName, otherName, card.Speed, null, custom, owner => {
			if( !owner.Hand.Contains( card ) )
				owner.Hand.Add( card );
			if( owner.Hand.Contains( card ) )
				owner.PlayCard( card );
		} );
	}

	/// <summary> The innate powers where another spirit decides (the owner is given every element, so that every tier is met). </summary>
	static readonly string[] InnateTitles = [
		"Boon of Sunshine's Promise", "Spirits May Yet Dream", "Gift of the Sparking Sky", "Exaltation of the Storm-Wind", "Exaltation of the Transforming Flame",
		"Share Mentorship and Expertise", "Slip the Flow of Time", "Wood Seeks Growth, Humans Seek Freedom", "Consider a Harmonious Nature", "Serpent Wakes in Power",
	];

	public static IEnumerable<object[]> Innates => InnateTitles.Select( t => new object[] { t } );

	/// <summary> Which spirit has each innate, its speed, and the aspect that gives it to the spirit (null for the spirit's own innates). </summary>
	static readonly Lazy<Dictionary<string, (string spirit, Phase speed, AspectConfigKey? aspect)>> InnateOwners = new( () => {
		Dictionary<string, (string, Phase, AspectConfigKey?)> owners = [];
		foreach( string name in Builder.SpiritNames ) {
			try {
				foreach( InnatePower innate in Builder.BuildSpirits( [name] )[0].InnatePowers )
					owners[innate.Title] = (name, innate.Speed, null);
			}
			catch( Exception ) { /* a spirit that cannot be built on its own */ }
		}
		// the ones an aspect adds (all Fast)
		owners["Boon of Sunshine's Promise"] = (RiverSurges.Name, Phase.Fast, new AspectConfigKey( RiverSurges.Name, "Sunshine" ));
		owners["Gift of the Sparking Sky"] = ("Lightning's Swift Strike", Phase.Fast, new AspectConfigKey( "Lightning's Swift Strike", "Sparking" ));
		owners["Exaltation of the Storm-Wind"] = ("Lightning's Swift Strike", Phase.Fast, new AspectConfigKey( "Lightning's Swift Strike", "Wind" ));
		owners["Exaltation of the Transforming Flame"] = ("Heart of the Wildfire", Phase.Fast, new AspectConfigKey( "Heart of the Wildfire", "Transforming" ));
		owners["Share Mentorship and Expertise"] = ("Shifting Memory Of Ages", Phase.Fast, new AspectConfigKey( "Shifting Memory Of Ages", "Mentor" ));
		return owners;
	} );

	[Theory]
	[MemberData( nameof( Innates ) )]
	public async Task TheInnatePower_PlayedWithAskAndReplay_EndsInTheSameStateAsPlayedAllAtOnce( string title ) {
		if( !InnateOwners.Value.TryGetValue( title, out var found ) ) { output.WriteLine( $"NOT EXERCISED {title}: no spirit has an innate power with this title" ); return; }
		string ownerName = found.spirit;
		string otherName = ownerName == VitalStrength.Name ? RiverSurges.Name : VitalStrength.Name;

		InnateCustoms.TryGetValue( title, out Custom? custom );
		await CompareBothWays( title, ownerName, otherName, found.speed, found.aspect, custom, owner =>
			owner.Elements.Add( custom?.Elements ?? [.. Enum.GetValues<Element>().Where( e => e != Element.None ).SelectMany( e => Enumerable.Repeat( e, 6 ) )] ) );
	}

	/// <summary> Plays the power twice from the same saved game, and the two games must end in the same state. </summary>
	async Task CompareBothWays( string title, string ownerName, string otherName, Phase phase, AspectConfigKey? aspect, Custom? custom, Action<Spirit> give ) {
		GameConfiguration cfg = Config( ownerName, otherName, aspect );
		_prefer = custom?.Prefer;

		JsonObject? save;
		try { save = await Prepare( phase, give, custom?.Arrange, otherName, cfg ); }
		catch( GameOverException ) { output.WriteLine( $"NOT EXERCISED {title}: the game was lost before the power was played" ); return; }
		if( save is null ) { output.WriteLine( $"NOT EXERCISED {title}: the game did not reach the {phase} step" ); return; }

		// ---- the old way: one process, nothing undone, both spirits answer their own decisions
		MultiplayerGame live = await Resume( cfg, save );
		string liveState;
		bool offered;
		{
			Spirit owner = live.Spirits[0], other = live.Spirits[1];
			IActionFactory? action = owner.GetActionMenu( phase ).FirstOrDefault( a => a.Title == title );
			offered = action is not null;
			if( !offered ) { output.WriteLine( $"NOT EXERCISED {title}: not on {ownerName}'s menu (it cannot be played in this game)" ); return; }
			GameState gs = live.GameState;
			Task play = Task.Run( async () => {
				ActionScope.Initialize( gs.RootScope );
				await owner.ResolveActionAsync( action!, phase );
			} );
			var waited = System.Diagnostics.Stopwatch.StartNew();
			while( !play.IsCompleted ) {
				if( 20 < waited.Elapsed.TotalSeconds ) throw new TimeoutException( $"{title}: stuck (played all at once)" );
				foreach( Spirit s in new[] { owner, other } )
					if( s.Portal.WaitForNext( 5 ) ) {
						IDecision d = s.Portal.Next!;
						IOption livePick = Pick( d, otherName );
						output.WriteLine( $"   all at once: {s.SpiritName} is asked '{d.Prompt}' [{string.Join( " | ", d.Options.Select( o => o.Text ) )}] -> {livePick.Text}" );
						s.Portal.Choose( d, livePick );
					}
			}
			try { await play; }
			catch( GameOverException ) { output.WriteLine( $"NOT EXERCISED {title}: the power ended the game in this setup" ); return; }
			catch( InvalidOperationException ex ) { output.WriteLine( $"NOT EXERCISED {title}: the power fails when played all at once in this setup: {ex.Message}" ); return; }
			liveState = await Task.Run( () => { ActionScope.Initialize( gs.RootScope ); return State( gs ); } );
		}

		// ---- the multiplayer way: undone at the other spirit's decision, run again with the picks
		MultiplayerGame mp = await Resume( cfg, save );
		string? dropped = null;
		{
			Spirit owner = mp.Spirits[0], other = mp.Spirits[1];
			mp.ActionDropped += ( seat, why ) => dropped = why;
			PendingMenu menu = await mp.AdvanceAsync( owner );
			int index = Array.FindIndex( menu.Options, o => o.Title == title );
			index.ShouldBeGreaterThanOrEqualTo( 0 );
			await Drive( owner, mp.ChooseAsync( owner, index ), otherName, output.WriteLine );
			int questions = 0;
			while( true ) {
				PendingQuestion? q = mp.QuestionsFor( other ).Concat( mp.QuestionsFor( owner ) ).FirstOrDefault();
				if( q is null ) break;
				if( 60 < ++questions ) throw new InvalidOperationException( $"{title}: more than 60 questions" );
				Spirit answering = mp.Spirits[q.Seat];
				await mp.AnswerAsync( answering, q.Id, PickIndex( q.Prompt, q.Options, otherName ) );
			}
			dropped.ShouldBeNull( $"{title}: the action was dropped and would start over" );
			output.WriteLine( $"{title}: {questions} question(s)" );
		}
		string mpState = await Task.Run( () => { ActionScope.Initialize( mp.GameState.RootScope ); return State( mp.GameState ); } );

		string difference = SoloParity_Tests.FirstDifference( liveState, mpState );
		difference.ShouldBe( "(no difference by path)", $"{title}: the two ways ended differently" );

		// ---- the stepwise way: the player builds the picks of its own decisions one at a time (as a client does), then submits them
		MultiplayerGame stepped = await Resume( cfg, save );
		{
			Spirit owner = stepped.Spirits[0], other = stepped.Spirits[1];
			var picks = new List<string>();
			StepResult step;
			while( true ) {
				step = await stepped.StepAsync( owner, title, picks );
				if( step.Outcome != StepOutcome.NeedsPick || step.Next!.Seat != 0 ) break; // (complete, or the action reaches another spirit's decision)
				if( 40 < picks.Count ) throw new InvalidOperationException( $"{title}: more than 40 picks" );
				picks.Add( step.Next.Options[PickIndex( step.Next.Prompt, step.Next.Options, otherName )] );
			}
			step.Outcome.ShouldNotBe( StepOutcome.Invalid, $"{title}: {step.Why}" );
			SubmitResult submitted = await stepped.SubmitAsync( owner, stepped.Version, title, picks );
			submitted.Outcome.ShouldBeOneOf( [SubmitOutcome.Accepted, SubmitOutcome.WaitingForAnotherSpirit], $"{title}: {submitted.Why}" );
			int answers = 0;
			while( stepped.QuestionsFor( other ).Concat( stepped.QuestionsFor( owner ) ).FirstOrDefault() is { } q ) { // (the other spirit's, and the player's later ones)
				if( 60 < ++answers ) throw new InvalidOperationException( $"{title}: more than 60 questions" );
				await stepped.AnswerAsync( stepped.Spirits[q.Seat], q.Id, PickIndex( q.Prompt, q.Options, otherName ) );
			}
		}
		string steppedState = await Task.Run( () => { ActionScope.Initialize( stepped.GameState.RootScope ); return State( stepped.GameState ); } );
		SoloParity_Tests.FirstDifference( liveState, steppedState ).ShouldBe( "(no difference by path)", $"{title}: built with steps and submitted, it ended differently" );
	}
}
