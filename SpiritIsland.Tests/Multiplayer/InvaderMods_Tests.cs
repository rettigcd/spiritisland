using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;
using Xunit.Abstractions;

namespace SpiritIsland.Tests.Multiplayer;

/// <summary>
/// The mods of docs/multi-spirit/SpaceModDecisions.md that ask a spirit a question during the Invader phase. Each scenario arranges a land
/// so that the mod fires in an Invader action played by seat 0, with the mod's owner as seat 1, then plays the Invader phase twice from the
/// same saved game: all at once the old way (both spirits answer live, nothing undone) and the multiplayer way (an action stops at the other
/// spirit's decision and is run again with the picks). Every decision is answered the same way in both, and the games must end in the same
/// state. A scenario in which the owner is never asked anything proves nothing and says so in the output.
/// </summary>
public class InvaderMods_Tests( ITestOutputHelper output ) {

	static readonly GameBuilder Builder = new(
		new Basegame.GameComponentProvider(),
		new BranchAndClaw.GameComponentProvider(),
		new FeatherAndFlame.GameComponentProvider(),
		new JaggedEarth.GameComponentProvider(),
		new NatureIncarnate.GameComponentProvider(),
		new Horizons.GameComponentProvider() );

	/// <param name="Name">The mod.</param>
	/// <param name="Owner">Its owner, seat 1.</param>
	/// <param name="Board">The board (0 is A, seat 0's; 1 is B, seat 1's) of the land that is arranged.</param>
	/// <param name="Arrange">Puts the mod and what it needs on the land, and an Invader action on it.</param>
	/// <param name="Aspect">The aspect of the owner that gives it the mod, if it is one.</param>
	/// <param name="Adversary">The adversary and its level, if the mod belongs to one.</param>
	record Scenario( string Name, string Owner, int Board, Func<Spirit, Space, Task> Arrange, string? Aspect = null, (string name, int level)? Adversary = null );

	/// <summary> The land has an Invader of each kind to ravage, build or explore with, and a Dahan. </summary>
	static async Task Populate( Space land ) {
		await land.AddDefaultAsync( Human.Explorer, 1, AddReason.Added );
		await land.AddDefaultAsync( Human.Town, 1, AddReason.Added );
		await land.AddDefaultAsync( Human.Dahan, 1, AddReason.Added );
	}

	/// <summary> The first round has no card in the Ravage slot: give it one, so that Ravage actions are played. </summary>
	static void ARavageCard() => GameState.Current.InvaderDeck.Ravage.Cards.Add( InvaderCard.Stage1( Terrain.Sands ) );

	/// <summary> Enough Cities to blight the land when they Ravage it, and a Ravage of it. </summary>
	static async Task RavageThatBlights( Space land ) {
		await land.AddDefaultAsync( Human.City, 3, AddReason.Added );
		land.Adjust( InvaderActionToken.DoRavage, 1 );
		ARavageCard();
	}

	/// <summary> A Ravage in which the Dahan destroy the Explorer (and it is destroyed, not removed). </summary>
	static async Task RavageThatDestroysAnExplorer( Space land ) {
		await land.AddDefaultAsync( Human.Explorer, 1, AddReason.Added );
		await land.AddDefaultAsync( Human.Dahan, 3, AddReason.Added );
		land.Adjust( InvaderActionToken.DoRavage, 1 );
		ARavageCard();
	}

	/// <summary> A public static method of a class that is internal to its project. </summary>
	static Task CallInternal( Type inProject, string typeName, string method, params object[] args )
		=> (Task)inProject.Assembly.GetType( typeName, throwOnError: true )!.GetMethod( method )!.Invoke( null, args )!;

	/// <summary>
	/// Invaders, Dahan, Blight, Disease, Beasts and both spirits' presence on the first lands of each board, so that most Fear cards and Blight
	/// cards have something to choose from.
	/// </summary>
	static async Task BusyIsland( GameState gs, bool withBlight = true, bool withInvaders = true ) {
		foreach( Board board in gs.Island.Boards ) {
			Space[] lands = [.. board.Spaces.ScopeTokens().Where( s => !s.SpaceSpec.IsOcean ).Take( 6 )];
			for( int i = 0; i < lands.Length; ++i ) {
				Space land = lands[i];
				switch( i % 3 ) {
					case 0:
						if( withInvaders ) {
							await land.AddDefaultAsync( Human.Explorer, 2, AddReason.Added );
							await land.AddDefaultAsync( Human.Town, 1, AddReason.Added );
						}
						await land.AddDefaultAsync( Human.Dahan, 2, AddReason.Added );
						break;
					case 1:
						if( withInvaders ) {
							await land.AddDefaultAsync( Human.City, 1, AddReason.Added );
							await land.AddDefaultAsync( Human.Explorer, 1, AddReason.Added );
						}
						await land.AddDefaultAsync( Human.Dahan, 1, AddReason.Added );
						if( withBlight ) land.Init( Token.Blight, 1 );
						break;
					default:
						if( withInvaders ) await land.AddDefaultAsync( Human.Town, 2, AddReason.Added );
						await land.AddDefaultAsync( Human.Dahan, 1, AddReason.Added );
						land.Init( Token.Disease, 1 );
						land.Init( Token.Beast, 1 );
						break;
				}
				if( i < 3 )
					foreach( Spirit spirit in gs.Spirits )
						land.Init( spirit.Presence.Token, 1 + i % 2 );
			}
		}
	}

	/// <summary> The terror level is worked out from how many Fear cards are left in the deck (3 for each level). </summary>
	static void SetTerrorLevel( GameState gs, int level ) {
		int cards = level switch { 1 => 9, 2 => 5, _ => 2 };
		gs.Fear.Deck.Clear();
		for( int i = 0; i < cards; ++i )
			gs.Fear.Deck.Push( new NullFearCard() );
		gs.Fear.TerrorLevel.ShouldBe( level );
	}

	/// <summary> Each Fear card, resolved at each terror level, on the busy island. Seat 0 plays the Invader phase and seat 1 is the other spirit. </summary>
	static IEnumerable<Scenario> FearCardScenarios() {
		foreach( IFearCard card in Builder.BuildFearCards() ) {
			string typeName = card.GetType().Name;
			for( int level = 1; level <= 3; ++level ) {
				int terror = level;
				yield return new Scenario( $"Fear card {( (IOption)card ).Text}, terror level {terror}", RiverSurges.Name, 0, async ( owner, land ) => {
					GameState gs = GameState.Current;
					await BusyIsland( gs );
					SetTerrorLevel( gs, terror );
					gs.Fear.ActivatedCards.Push( Builder.BuildFearCards().First( c => c.GetType().Name == typeName ) );
				} );
			}
		}
	}

	/// <summary>
	/// Each Blight card, drawn when the card in play runs out of Blight during a Ravage that blights a land: its "Immediately" effect then runs
	/// inside the Invader action. (The card in play is a Still Healthy card, which draws the next card when it runs out.)
	/// </summary>
	static IEnumerable<Scenario> BlightCardScenarios() {
		foreach( BlightCard card in Builder.BuildBlightCards() ) {
			string typeName = card.GetType().Name;
			yield return new Scenario( $"Blight card {card.Name}, drawn during a Ravage", RiverSurges.Name, 0, async ( owner, land ) => {
				GameState gs = GameState.Current;
				await BusyIsland( gs, withBlight: false, withInvaders: false ); // (Blight on the island cascades, and a Ravage of many lands would run the card out: the game would be lost)
				var inPlay = new NatureIncarnate.ThrivingCrops { CardFlipped = true };
				gs.BlightCard = inPlay;
				inPlay.InitBlight( 1 ); // the first Blight that is taken runs it out
				gs.BlightCards = [Builder.BuildBlightCards().First( c => c.GetType().Name == typeName ), new NullBlightCard()]; // (a Still Healthy card that is drawn can run out too)
				await RavageThatBlights( land );
			} );
		}
	}

	static readonly Scenario[] Scenarios = [
		new( "Sweltering Exhaustion (skip a Ravage or Build)", RiverSurges.Name, 0, async ( owner, land ) => {
			await Populate( land );
			land.Adjust( new Horizons.SkipRavageOrBuild( "Sweltering Exhaustion", owner ), 1 );
			land.Adjust( InvaderActionToken.DoRavage, 1 );
			ARavageCard();
		} ),
		new( "Choke the Land With Green (skip a Ravage)", "A Spread of Rampant Green", 0, async ( owner, land ) => {
			await Populate( land );
			land.Init( owner.Presence.Token, 2 ); // a sacred site
			land.Adjust( InvaderActionToken.DoRavage, 1 );
			ARavageCard();
		} ),
		new( "Choke the Land With Green (skip a Build)", "A Spread of Rampant Green", 0, async ( owner, land ) => {
			await Populate( land );
			land.Init( owner.Presence.Token, 2 );
			land.Adjust( InvaderActionToken.DoBuild, 1 );
		} ),
		new( "Lands Hostile to Humanity (a sacred site as Badlands)", "Keeper of the Forbidden Wilds", 0, async ( owner, land ) => {
			await Populate( land );
			land.Init( owner.Presence.Token, 2 );
			land.Adjust( InvaderActionToken.DoRavage, 1 );
			ARavageCard();
		}, Aspect: "Spreading Hostility" ),
		new( "Warn of Impending Conflict (Dahan go early)", "Hearth Vigil", 0, async ( owner, land ) => {
			await Populate( land );
			await land.AddDefaultAsync( Human.Dahan, 3, AddReason.Added );
			land.Init( owner.Presence.Token, 1 ); // it only works where the spirit has presence
			await WarnOfImpendingConflict.Option1Async( owner );
			land.Adjust( InvaderActionToken.DoRavage, 1 );
			ARavageCard();
		} ),
		new( "Terror of a Slowly Unfolding Plague (allow a Build the Disease stops)", "Vengeance as a Burning Plague", 0, async ( owner, land ) => {
			await Populate( land );
			land.Init( owner.Presence.Token, 1 );
			land.Init( Token.Disease, 1 );
			land.Adjust( new JaggedEarth.TerrorOfASlowlyUnfoldingPlague( owner ), 1 );
			land.Adjust( InvaderActionToken.DoBuild, 1 );
		} ),
		new( "All Things Weaken (which presence the Blight destroys, asked of the land's board)", RiverSurges.Name, 1, async ( owner, land ) => {
			GameState.Current.AddIslandMod( new JaggedEarth.DestroyerOfBeastsAndPresence() ); // (the card adds it at the start of the next round)
			await land.AddDefaultAsync( Human.City, 3, AddReason.Added ); // enough damage to blight the land
			land.Init( owner.Presence.Token, 1 );
			Space next = land.Adjacent_Existing.First( a => !a.SpaceSpec.IsOcean );
			next.Init( owner.Presence.Token, 1 ); // 1 presence in an adjacent land is destroyed too: the board's spirit picks which
			land.Adjust( InvaderActionToken.DoRavage, 1 );
			ARavageCard();
		} ),
		new( "Sworn to Victory (Thunderspeaker: a Dahan destroyed in a Ravage costs its presence)", Basegame.Thunderspeaker.Name, 0, async ( owner, land ) => {
			await Populate( land );
			land.Init( owner.Presence.Token, 1 );
			land.Adjust( InvaderActionToken.DoRavage, 1 );
			ARavageCard();
		} ),
		new( "Hold the Island Fast, tier 1 (Stone: pay Energy to take the Blight from the box)", JaggedEarth.StonesUnyieldingDefiance.Name, 0, async ( owner, land ) => {
			owner.Energy = 5;
			land.Init( owner.Presence.Token, 1 );
			await CallInternal( typeof( JaggedEarth.GameComponentProvider ), "SpiritIsland.JaggedEarth.HoldTheIslandFastWithABulwarkOfWill", "Option1", owner );
			await RavageThatBlights( land );
		} ),
		new( "Frightful Shadows Elude Destruction (push the presence a Blight would destroy)", Basegame.Shadows.Name, 0, async ( owner, land ) => {
			land.Init( owner.Presence.Token, 1 );
			await RavageThatBlights( land );
		}, Aspect: Basegame.DarkFire.Name ),
		new( "Vengeance of the Dead (damage where a destroyed Town or Dahan was)", RiverSurges.Name, 0, async ( owner, land ) => {
			await Populate( land );
			Space next = land.Adjacent_Existing.First( a => !a.SpaceSpec.IsOcean );
			await Populate( next );
			land.Adjust( new Basegame.VengeanceOfTheDead.DealVengeanceDamageOnDestroy( owner.Target( land ), [next.SpaceSpec] ), 1 );
			land.Adjust( InvaderActionToken.DoRavage, 1 );
			ARavageCard();
		} ),
		new( "Coursing Paths (Bargain of Coursing Paths: move what is added to the marked land)", RiverSurges.Name, 0, ( owner, land ) => {
			Type type = typeof( BargainOfCoursingPaths ).GetNestedType( "CoursingPaths", System.Reflection.BindingFlags.NonPublic )!;
			land.Adjust( (IToken)Activator.CreateInstance( type, owner )!, 1 );
			land.Adjust( InvaderActionToken.DoExplore, 1 );
			return Task.CompletedTask;
		} ),
		new( "Sweden level 5, Mining Rush (a Town where the Blight is, asked of the land's board)", RiverSurges.Name, 1, async ( owner, land ) => {
			await RavageThatBlights( land );
		}, Adversary: (Basegame.Sweden.Name, 5) ),
		new( "Russia level 2, A Sense of Pending Disaster (push the Explorer a Ravage destroys)", RiverSurges.Name, 1, async ( owner, land ) => {
			await RavageThatDestroysAnExplorer( land );
		}, Adversary: (JaggedEarth.Russia.Name, 2) ),
		.. FearCardScenarios(),
		.. BlightCardScenarios(),
	];

	public static IEnumerable<object[]> Names => Scenarios.Select( s => new object[] { s.Name } );

	static GameConfiguration Config( Scenario scenario ) {
		var cfg = new GameConfiguration { ShuffleNumber = 7 }.ConfigSpirits( VitalStrength.Name, scenario.Owner ).ConfigBoards( "A", "B" );
		if( scenario.Adversary is var (adversary, level) )
			cfg.ConfigAdversary( adversary, level );
		return scenario.Aspect is null ? cfg : cfg.ConfigAspects( new AspectConfigKey( scenario.Owner, scenario.Aspect ) );
	}

	/// <summary> Every decision is answered the same way in both runs, whatever order the options come in: the first by text. </summary>
	static IOption Pick( IDecision decision ) => decision.Options.OrderBy( o => o.Text, StringComparer.Ordinal ).First();

	static int PickIndex( string[] options ) => Array.IndexOf( options, options.Order( StringComparer.Ordinal ).First() );

	static async Task<PendingMenu> Drive( Spirit spirit, Task<PendingMenu> call, List<string>? log = null ) {
		var waited = System.Diagnostics.Stopwatch.StartNew();
		while( !call.IsCompleted ) {
			if( 20 < waited.Elapsed.TotalSeconds ) throw new TimeoutException( "stuck waiting for a decision of " + spirit.SpiritName );
			if( !spirit.Portal.WaitForNext( 20 ) ) continue;
			IDecision decision = spirit.Portal.Next!;
			IOption pick = Pick( decision );
			log?.Add( $"{spirit.SpiritName}: {decision.Prompt} [{string.Join( " | ", decision.Options.Select( o => o.Text ) )}] -> {pick.Text}" );
			spirit.Portal.Choose( decision, pick );
		}
		return await call;
	}

	static async Task<MultiplayerGame> Resume( GameConfiguration cfg, JsonObject save ) {
		JsonObject file = MultiplayerGameFile.ToJson( cfg, save.DeepClone().AsObject() );
		JsonObject throughText = JsonNode.Parse( file.ToJsonString() )!.AsObject();
		return await Task.Run( () => MultiplayerGameFile.FromJson( throughText, Builder ).Game );
	}

	/// <summary> The game state without its Phase (a multiplayer game moves on when the Invader phase ends; a game played all at once does not). </summary>
	static string State( GameState gs ) {
		JsonObject json = gs.ToJson( new GameStateSerializationContext( gs ) );
		json.Remove( "Phase" );
		return json.ToJsonString();
	}

	[Theory]
	[MemberData( nameof( Names ) )]
	public async Task TheMod_InTheInvaderPhase_EndsInTheSameStateWhetherPlayedAllAtOnceOrWithAskAndReplay( string name ) {
		Scenario scenario = Scenarios.Single( s => s.Name == name );
		GameConfiguration cfg = Config( scenario );

		// ---- the game at the start of the Invader phase, with the land arranged
		var start = new MultiplayerGame( Builder.BuildGame( cfg ) );
		foreach( Spirit spirit in start.Spirits ) {
			PendingMenu menu = await start.AdvanceAsync( spirit );
			while( menu.Kind == MenuKind.Init )
				menu = await Drive( spirit, start.ChooseAsync( spirit, 0 ) );
		}
		foreach( Spirit spirit in start.Spirits ) {
			PendingMenu menu = await start.AdvanceAsync( spirit );
			while( menu.Kind == MenuKind.Growth )
				menu = await Drive( spirit, start.ChooseAsync( spirit, 0 ) );
			if( menu.Kind == MenuKind.PlayCards )
				await Drive( spirit, start.ChooseAsync( spirit, 0 ) );
		}
		foreach( Spirit spirit in start.Spirits ) {
			PendingMenu menu = await start.AdvanceAsync( spirit );
			if( menu.Kind == MenuKind.Fast )
				await start.ChooseAsync( spirit, MultiplayerGame.Done );
		}
		start.Step.ShouldBe( SyncStep.Invaders );
		JsonObject save = await Task.Run( async () => {
			GameState gs = start.GameState;
			ActionScope.Initialize( gs.RootScope );
			Space land = gs.Island.Boards[scenario.Board].Spaces.ScopeTokens().First( s => !s.SpaceSpec.IsOcean );
			await scenario.Arrange( start.Spirits[1], land );
			return start.Save();
		} );

		// ---- the old way: one process, nothing undone, both spirits answer their own decisions
		MultiplayerGame live = await Resume( cfg, save );
		GameState liveState = live.GameState;
		var liveLog = new List<string>();
		Task play = Task.Run( async () => {
			ActionScope.Initialize( liveState.RootScope );
			var gates = new InvaderGates( liveState );
			while( gates.Peek() is { } next ) {
				await gates.RunNextAsync();
				liveLog.Add( $"   after {next.Label}: A2 = {liveState.Island.Boards[0].Spaces.ScopeTokens().First( s => s.SpaceSpec.Label == "A2" ).Summary}" );
			}
		} );
		var waited = System.Diagnostics.Stopwatch.StartNew();
		int liveQuestions = 0;
		while( !play.IsCompleted ) {
			if( 30 < waited.Elapsed.TotalSeconds ) throw new TimeoutException( $"{name}: stuck (played all at once)" );
			foreach( Spirit s in live.Spirits )
				if( s.Portal.WaitForNext( 5 ) ) {
					IDecision d = s.Portal.Next!;
					++liveQuestions;
					IOption pick = Pick( d );
					liveLog.Add( $"{s.SpiritName}: {d.Prompt} [{string.Join( " | ", d.Options.Select( o => o.Text ) )}] -> {pick.Text}" );
					s.Portal.Choose( d, pick );
				}
		}
		try { await play; }
		catch( GameOverException over ) { output.WriteLine( $"NOT EXERCISED {name}: the game ended in this setup ({over.Message})" ); return; }
		string liveJson = await Task.Run( () => { ActionScope.Initialize( liveState.RootScope ); return State( liveState ); } );

		// ---- the multiplayer way
		MultiplayerGame mp = await Resume( cfg, save );
		// a rollback is a save and a load of the same game: it must give the same game back
		string beforeRollback = await Task.Run( () => { ActionScope.Initialize( mp.GameState.RootScope ); return State( mp.GameState ); } );
		await Task.Run( () => { ActionScope.Initialize( mp.GameState.RootScope ); mp.Load( mp.Save() ); } );
		string afterRollback = await Task.Run( () => { ActionScope.Initialize( mp.GameState.RootScope ); return State( mp.GameState ); } );
		SoloParity_Tests.FirstDifference( beforeRollback, afterRollback ).ShouldBe( "(no difference by path)", $"{name}: a save and load changes the game" );
		string? dropped = null;
		mp.ActionDropped += ( seat, why ) => dropped = why;
		Spirit first = mp.Spirits[0];
		int questions = 0, actions = 0;
		var mpLog = new List<string>();
		PendingMenu invaders = await mp.AdvanceAsync( first );
		Task<string> Builds() => Task.Run( () => { ActionScope.Initialize( mp.GameState.RootScope ); return string.Join( " ", new[] { "A1", "A2", "A5" }.Select( l => { var sp = mp.GameState.Island.Boards[0].Spaces.ScopeTokens().First( s => s.SpaceSpec.Label == l ); return $"{l}:build={sp[InvaderActionToken.DoBuild]},T={sp.Summary}"; } ) ); } );
		mpLog.Add( "   at the start: " + await Builds() );
		while( invaders.Kind == MenuKind.Invaders ) {
			string lastLabel = mp.NextInvaderAction!.Label;
			await Drive( first, mp.ChooseAsync( first, 0 ), mpLog );
			mpLog.Add( $"   after choosing {lastLabel}: " + await Builds() );
			++actions;
			while( mp.Spirits.SelectMany( s => mp.QuestionsFor( s ) ).FirstOrDefault() is { } q ) {
				if( 60 < ++questions ) throw new InvalidOperationException( $"{name}: more than 60 questions" );
				mpLog.Add( $"{mp.Spirits[q.Seat].SpiritName} (side channel): {q.Prompt} [{string.Join( " | ", q.Options )}] -> {q.Options[PickIndex( q.Options )]}" );
				await mp.AnswerAsync( mp.Spirits[q.Seat], q.Id, PickIndex( q.Options ) );
				mpLog.Add( "   after the answer: " + await Builds() + " next=" + mp.NextInvaderAction?.Label );
			}
			mpLog.Add( $"   after {mp.NextInvaderAction?.Label ?? lastLabel}: A2 = {await Task.Run( () => { ActionScope.Initialize( mp.GameState.RootScope ); return mp.GameState.Island.Boards[0].Spaces.ScopeTokens().First( s => s.SpaceSpec.Label == "A2" ).Summary; } )}" );
			invaders = await mp.AdvanceAsync( first );
		}
		dropped.ShouldBeNull( $"{name}: an action was dropped and started over" );
		mp.Step.ShouldNotBe( SyncStep.Invaders );
		string mpJson = await Task.Run( () => { ActionScope.Initialize( mp.GameState.RootScope ); return State( mp.GameState ); } );

		foreach( string line in liveLog ) output.WriteLine( "   all at once: " + line );
		foreach( string line in mpLog ) output.WriteLine( "   ask and replay: " + line );
		output.WriteLine( $"{name}: {actions} Invader actions; {liveQuestions} decisions played all at once ({questions} of them put to another spirit's side channel)" );
		if( liveQuestions == 0 )
			output.WriteLine( $"NOT EXERCISED {name}: nobody was asked anything" );
		string Lands( string json ) => string.Join( " ", new[] { "A1", "A2" }.Select( l => l + "=" + JsonNode.Parse( json )!["Tokens"]!["Spaces"]![l]!["Tokens"]!.ToJsonString() ) );
		SoloParity_Tests.FirstDifference( liveJson, mpJson ).ShouldBe( "(no difference by path)", $"{name}: the two ways ended differently; all at once {Lands( liveJson )}; ask and replay {Lands( mpJson )}; start {Lands( State( start.GameState ) )}" );
	}
}
