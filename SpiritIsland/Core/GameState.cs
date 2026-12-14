using SpiritIsland.Log;

namespace SpiritIsland;

public class GameState : IHaveMemento {

	public static GameState Current => ActionScope.Current!.GameState;

	/// <summary>
	/// Caches the root ActionScope created when GameState constructed,
	/// Allowing UI thread to access it also.
	/// </summary>
	public readonly ActionScope RootScope;

	#region constructors

	public GameState(Spirit[] spirits,Board[] boards, int gameNumber = 0 ){
		if(spirits.Length==0) throw new ArgumentException("Game must include at least 1 spirit");

		RootScope = new ActionScope(this);
		ActionScope.Initialize(RootScope); // This must be called on all Execution Contexts 

		Island = new Island( boards );
		Spirits = spirits;
		ShuffleNumber = gameNumber;

		// Note: don't init invader deck here, let users substitute
		RoundNumber = 1;
		Fear = new Fear( this );
		Tokens = new Tokens_ForIsland();
		BlightCard = new NullBlightCard(); // do AFTER Tokens.  auto-binds to the tokens to hold blight

		AddTimePassesAction( Tokens );
		AddTimePassesAction( Healer );


	}
	public int ShuffleNumber { get; } // used to generate different shuffle #s

	/// <summary>
	/// Called AFTER everything has been configured. and BEFORE players make first move.
	/// </summary>
	public void Initialize() {
		PlaceStartingTokens(); 
		InitialExplore();
		InitSpirits();// ManyMinds requires the beast to be in place, so this goes after tokens are placed.
		BlightCard.OnGameStart( this );
	}

	void InitialExplore() {
		InSetupExplore = true;
		try {
			InvaderDeck.InitExploreSlotAsync().Wait();
			InvaderDeck.Explore.Execute( this ).Wait();
			InvaderDeck.AdvanceAsync().Wait();
		} finally {
			InSetupExplore = false;
		}
	}

	/// <summary>
	/// True during setup's Explore, which runs before any player can answer a prompt (it is waited on, not awaited):
	/// effects triggered by it must decide without asking (France level 6).
	/// </summary>
	public bool InSetupExplore { get; private set; }

	void PlaceStartingTokens() {
		foreach(var board in Island.Boards) {
			Tokens[board[2]].Disease.Init( 1 );
			var lowest = board.Spaces.Skip( 1 ).OfType<SingleSpaceSpec>().First( s => s.StartUpCounts.IsEmpty );
			Tokens[lowest].Beasts.Adjust( 1 );
		}

		foreach(var board in Island.Boards)
			foreach(var space in board.Spaces)
				((SingleSpaceSpec)space).InitTokens( Tokens[space] );
	}

	/// <summary>  Calls each spirit's InitSpirit(board,gameState) method </summary>
	void InitSpirits() {
		if(Spirits.Length != Island.Boards.Length)
			throw new InvalidOperationException( "# of spirits and islands must match" );
		for(int i = 0; i < Spirits.Length; ++i)
			Spirits[i].InitSpirit( Island.Boards[i], this );
	}

	#endregion

	// base-1,  game starts in round-1
	public int RoundNumber { get; private set; }
	public Phase Phase { get; set; }

	public IAdversary? Adversary { get; set; } // Set later to the None advrsary

	// == Components ==
	public Fear Fear { get; }
	public Island Island { get; set; }
	public Spirit[] Spirits { get; }

	public Tokens_ForIsland Tokens { get; }

	public List<SpaceSpec> OtherSpaces = []; // Currently only used for EndlessDarkness
	public List<object> ReminderCards = []; // !!! Save to Memento

	public PowerCardDeck? MajorCards {get; set; } // !!! set later
	public PowerCardDeck? MinorCards {get; set;	} // !!! set later
	public readonly Healer Healer = new Healer();

	public List<BlightCard> BlightCards = []; // Deck of Blight Cards
	public BlightCard BlightCard { 
		get => _blightCard; 
		set { 
			_blightCard = value;
			_blightCard.Bind(this);
		}
	}
	BlightCard _blightCard = new NullBlightCard(); // !!!

	public GameOverLogEntry? Result = null;

	public event Action<ILogEntry>? NewLogEntry; // API

	public IEnumerable<Space> Spaces => SpaceSpecs.Select(s => Tokens[s]);
	public IEnumerable<Space> Spaces_Existing => SpaceSpecs_Existing.Select(s => Tokens[s]);
	public IEnumerable<Space> Spaces_Unfiltered => SpaceSpecs_Unfiltered.Select(s => Tokens[s]);

	/// <summary> Non-stasis + InPlay </summary>
	public IEnumerable<SpaceSpec> SpaceSpecs => Island.Boards.SelectMany(b => b.Spaces).Distinct();
	/// <summary> All Non-stasis (even not-in-play) </summary>
	public IEnumerable<SpaceSpec> SpaceSpecs_Existing => Island.Boards.SelectMany(b => b.Spaces_Existing).Distinct();
	/// <summary> Includes "Other" spaces like EndlessDark. </summary>
	public IEnumerable<SpaceSpec> SpaceSpecs_Unfiltered => Island.Boards.SelectMany(b => b.Spaces_Unfiltered).Distinct().Union(OtherSpaces);

	public InvaderDeck InvaderDeck { 
		get { return _invaderDeck ??= InvaderDeckBuilder.Default.Build(); }
		set { _invaderDeck = value; }
	}
	InvaderDeck? _invaderDeck;

	public void AddIslandMod( BaseModEntity mod ) {
		Tokens.AddIslandMod( mod );
		// (it otherwise counts a land only when a piece next arrives there or leaves)
		if( mod is DynamicToken dynamic ) dynamic.UpdateAll( Spaces_Unfiltered );
	}
	public void RemoveIslandMod( BaseModEntity mod ) => Tokens.RemoveIslandMod( mod );

	public void AddToAllActiveSpaces( BaseModEntity mod ) {
		foreach(var space in Spaces_Existing)
			space.Adjust(mod,1);
	}

	#region Win / Loss

	readonly List<Action<GameState>> WinLossChecks = [];

	/// <summary>
	/// Used to add the standard TerrorLevelVictory check or custom Adversary checks
	/// </summary>
	public void AddStandardWinLossChecks() {
		WinLossChecks.Add( CheckTerrorLevelVictory );
		WinLossChecks.Add( CheckIfSpiritIsDestroyed );
		WinLossChecks.Add( CheckIfTimeRunsOut );
	}

	public void AddWinLossCheck( Action<GameState> action ) => WinLossChecks.Add( action );

	/// <summary> Throws GameOverException when Win or Loss condition is met. </summary>
	public void CheckWinLoss() {
		foreach(Action<GameState> check in WinLossChecks)
			check(this);
	}

	// Win Loss Predicates
	static void CheckTerrorLevelVictory( GameState gs ){

		bool NoCity( Space space ) => space.Sum( Human.City ) == 0;
		bool NoCityOrTown( Space space ) => space.SumAny( Human.Town_City ) == 0;
		bool NoInvader( Space space ) => !space.HasInvaders();
		var (filter,description) = gs.Fear.TerrorLevel switch {
			4 => (_ => true, "Victory"),
			3 => ((Func<Space,bool>)NoCity, "no cities"),
			2 => (NoCityOrTown, "no towns or cities"),
			_ => (NoInvader, "no invaders")
		};
		if(ActionScope.Current.Spaces_Unfiltered.All( filter ) )
			GameOverException.Win($"Terror Level {gs.Fear.TerrorLevel} - {description}");
	}

	static void CheckIfSpiritIsDestroyed( GameState gs ) {
		foreach(Spirit spirit in gs.Spirits)
			if(!spirit.Presence.IsOnIsland)
				GameOverException.Lost( $"{spirit.SpiritName} is Destroyed" );
	}

	static void CheckIfTimeRunsOut( GameState gs ) {
		var deck = gs.InvaderDeck;
		if(deck.Explore.Cards.Count == 0 && deck.UnrevealedCards.Count == 0)
			GameOverException.Lost( "Time runs out" );
	}

	#endregion

	public void Log( ILogEntry entry ) => NewLogEntry?.Invoke( entry );
	public async Task TriggerTimePasses() {

		// Clear Defend
		foreach(var s in ActionScope.Current.Spaces_Unfiltered )
			s.Defend.Clear();

		await RunTimePassesActions();

		++RoundNumber;
	}

	// - Events -


	#region Configuration - TERRAIN


	// !! If we decide to split up Config stuff, move this to ActionScope
	// because ActionCategory is the Key and this has nothing to do with GameState other than it holds Config info
	readonly TerrainMapper DefaultTerrain = new TerrainMapper(); // Default
	readonly Dictionary<ActionCategory,TerrainMapper> _terrains = [];
	public TerrainMapper Terrain_ForBlight = new TerrainMapper(); // This is ONLY called for blight inside gamestate.

	public TerrainMapper GetTerrain( ActionCategory cat ) => _terrains.TryGetValue( cat, out TerrainMapper? value ) ? value : DefaultTerrain;

	public void ReplaceTerrain(Func<TerrainMapper,TerrainMapper> replacer, params ActionCategory[] cats ) {
		foreach(var cat in cats)
			_terrains[cat] = replacer( GetTerrain(cat) );
	}

	#endregion Configuration - TERRAIN

	#region Memento

	object IHaveMemento.Memento {
		get => new MyMemento( this );
		set => ((MyMemento)value).Restore( this );
	}

	class MyMemento {
		public MyMemento(GameState src) {
			_mementos.SaveMany( src.Spirits );
			_mementos.Save( src.MajorCards! );
			_mementos.Save( src.MinorCards! );
			_mementos.Save( src.InvaderDeck );
			_mementos.Save( src.Fear );
			_mementos.Save( src.BlightCard );
			_mementos.Save( src.Island );
			_mementos.Save( src.Tokens );
			_mementos.Save( src._timePassesActions );
			_mementos.Save( src._postInvaderPhaseActions );
			_mementos.Save( src._preInvaderPhaseActions);

			_roundNumber        = src.RoundNumber;
			_isBlighted         = src.BlightCard.CardFlipped;
		}

		public void Restore(GameState src ) {
			_mementos.Restore();

			src.RoundNumber = _roundNumber;
			src.BlightCard.CardFlipped = _isBlighted;
			src.RoundScope.Clear();
		}

		readonly int _roundNumber;
		readonly bool _isBlighted;
		readonly Dictionary<IHaveMemento,object> _mementos = [];
	}

	#endregion Memento

	#region Hooks

	public Task RunPreInvaderActions() => _preInvaderPhaseActions.Run(this);
	public void AddPreInvaderPhaseAction(IRunBeforeInvaderPhase action) => _preInvaderPhaseActions.Add(action);
	public void RemovePreInvaderPhaseAction(IRunBeforeInvaderPhase action) => _preInvaderPhaseActions.Remove(action);
	readonly PreInvaderPhaseActionList _preInvaderPhaseActions = new();

	public Task RunPostInvaderActions() => _postInvaderPhaseActions.Run(this);
	public void AddPostInvaderPhase(IRunAfterInvaderPhase action) => _postInvaderPhaseActions.Add(action);
	readonly PostInvaderPhaseActionList _postInvaderPhaseActions = new();

	public readonly Dictionary<string,object> RoundScope = [];

	public Task RunTimePassesActions() { 
		RoundScope.Clear();
		return _timePassesActions.Run(this);
	}
	public void AddTimePassesAction( IRunWhenTimePasses action ) => _timePassesActions.Add(action);

	/// <summary> The time-passes actions that ask this spirit something and have not run yet. </summary>
	public IPromptsSpiritWhenTimePasses[] TimePassesPromptsFor( Spirit spirit )
		=> [.. _timePassesActions.Actions.OfType<IPromptsSpiritWhenTimePasses>().Where( a => a.Spirit == spirit )];

	/// <summary>
	/// Runs one of those actions now (the multiplayer TimePasses step) and takes it out of the list, so that
	/// <see cref="TriggerTimePasses"/> does not run it a second time.
	/// </summary>
	public async Task RunTimePassesPromptAsync( IPromptsSpiritWhenTimePasses action ) {
		await action.TimePasses( this );
		if( action.RemoveAfterRun )
			_timePassesActions.Remove( action );
	}
	readonly TimePassesActionList _timePassesActions = new();

	#endregion

	#region Json

	/// <summary>
	/// Only the entries covered by TimePassesActionRegistry (Tokens_ForIsland/Healer/Spirit, plus
	/// anything implementing ISerializableTimePassesAction) round-trip; the registry throws for anything
	/// else. Restoring onto a GameState already reconstructed
	/// through the normal constructor + InitSpirits (which already re-added the free entries) is safe:
	/// the deserialized list replaces _timePassesActions wholesale with an equivalent one, same
	/// identities/order.
	/// </summary>
	public JsonArray TimePassesActionsToJson( ISerializationContext ctx ) => _timePassesActions.ToJson( ctx, TimePassesActionRegistry.Serialize );

	public void RestoreTimePassesActionsFromJson( JsonArray json, ISerializationContext ctx ) => _timePassesActions.RestoreFromJson( json, ctx, TimePassesActionRegistry.Deserialize );

	/// <summary>
	/// IRunBeforeInvaderPhase.ToJson(ctx) is a plain interface member (unlike IRunWhenTimePasses, no
	/// name collision risk to avoid), so serialization is just calling it directly - only
	/// PreInvaderPhaseActionRegistry's deserialize side needs a lookup. Same coverage caveat as above:
	/// only registered tags round-trip (SlowDissolutionOfWillMod, SlaveRebellion, LandStrippedBare) -
	/// the 7 self-registering BlightCards satisfy ToJson for free via BlightCard's own virtual
	/// implementation but have no reader registered, so deserializing one still throws.
	/// </summary>
	public JsonArray PreInvaderPhaseActionsToJson( ISerializationContext ctx ) => _preInvaderPhaseActions.ToJson( ctx, ( action, c ) => action.ToJson( c ) );

	public void RestorePreInvaderPhaseActionsFromJson( JsonArray json, ISerializationContext ctx ) => _preInvaderPhaseActions.RestoreFromJson( json, ctx, PreInvaderPhaseActionRegistry.Deserialize );

	/// <summary>
	/// Same shape as PreInvaderPhaseActionsToJson/RestorePreInvaderPhaseActionsFromJson above -
	/// IRunAfterInvaderPhase.ToJson(ctx) is a plain interface member, so only the deserialize side needs
	/// a lookup (PostInvaderPhaseActionRegistry). TriggerAfterNoRavageOrBuild is currently the only
	/// registered entry.
	/// </summary>
	public JsonArray PostInvaderPhaseActionsToJson( ISerializationContext ctx ) => _postInvaderPhaseActions.ToJson( ctx, ( action, c ) => action.ToJson( c ) );

	public void RestorePostInvaderPhaseActionsFromJson( JsonArray json, ISerializationContext ctx ) => _postInvaderPhaseActions.RestoreFromJson( json, ctx, PostInvaderPhaseActionRegistry.Deserialize );

	/// <summary>
	/// BlightCards (plural) is the not-yet-drawn pool StillHealthyBlightCard.Side2Depleted consumes from
	/// (gs.BlightCard = gs.BlightCards[0]; gs.BlightCards.RemoveAt(0);) - distinct from the single active
	/// GameState.BlightCard (section 7, already covered by BlightCard.ToJson/FromJson). Reuses the same
	/// BlightCardRegistry; no new registration needed since every concrete BlightCard already registers
	/// itself there.
	/// </summary>
	public JsonArray BlightCardsToJson( ISerializationContext ctx ) => new JsonArray( DrawableBlightCards.Select( bc => (JsonNode)bc.ToJson( ctx ) ).ToArray() );

	/// <summary>
	/// The cards of the pool that can ever be drawn. A card is only drawn when a Still Healthy card runs out of blight a second time;
	/// depleting any other card loses the game, so no card after the first one that is not Still Healthy (which can itself still
	/// be drawn) is ever reached. A save keeps only these.
	/// </summary>
	public IEnumerable<BlightCard> DrawableBlightCards {
		get {
			if( BlightCard.CardFlipped && BlightCard is not StillHealthyBlightCard ) yield break; // depleting it again loses the game, so nothing more is drawn (a drawn card comes into play flipped)
			foreach( BlightCard card in BlightCards ) {
				yield return card;
				if( card is not StillHealthyBlightCard ) yield break;
			}
		}
	}

	public void RestoreBlightCardsFromJson( JsonArray json, ISerializationContext ctx ) => BlightCards = json.Select( n => BlightCard.FromJson( (JsonArray)n!, ctx ) ).ToList();

	/// <summary>
	/// ReminderCards is pure UI state (StatusPanel reminder-icon list) - its only real producer is CommandBeasts, which is independently restored
	/// into Spirits[0].Mods via SpiritModRegistry (it's an ISerializableSpiritMod). Resolving by Title
	/// against that already-restored Mods bucket, rather than constructing a second, disconnected
	/// CommandBeasts, matters because ActivateAsync calls gs.ReminderCards.Remove(this) on the live Mods
	/// instance - a mismatched duplicate would silently fail to remove itself (List&lt;object&gt;.Remove
	/// uses reference equality; CommandBeasts has no Equals override), leaving a stale icon after the
	/// card is used. Same recurring identity-resolution shape as InvaderSlotByLabel/BlightCard/
	/// ExistingSpaceEntity&lt;T&gt;. Restore ordering matters: RestoreReminderCardsFromJson must run after
	/// each Spirit's own RestoreFromJson (which restores Mods).
	/// </summary>
	public JsonArray ReminderCardsToJson( ISerializationContext ctx ) => new JsonArray(
		ReminderCards.Select( r => r switch {
			CommandBeasts cb => (JsonNode)new JsonArray( "CommandBeasts", cb.Title ),
			_ => throw new NotSupportedException( $"GameState.ReminderCardsToJson doesn't support {r.GetType().Name} yet - CommandBeasts is the only known producer." )
		} ).ToArray()
	);

	public void RestoreReminderCardsFromJson( JsonArray json, ISerializationContext ctx ) => ReminderCards = json.Select( n => {
		var entry = (JsonArray)n!;
		return entry[0]!.GetValue<string>() switch {
			"CommandBeasts" => (object)Spirits[0].Mods.OfType<CommandBeasts>().First( cb => cb.Title == entry[1]!.GetValue<string>() ),
			var kind => throw new NotSupportedException( $"Unknown ReminderCard kind '{kind}'" )
		};
	} ).ToList();

	/// <summary>
	/// Composes every section above (plus Fear/InvaderDeck/PowerCardDeck's own ToJson) into the full
	/// mutable state a restore needs. Deliberately excludes Adversary identity/wiring - the caller
	/// already has to know which adversary to build before it can construct a matching target GameState
	/// to restore onto (see RestoreFromJson's precondition), so there's nothing for this method itself to
	/// capture. MajorCards/MinorCards are asserted non-null (`!`) the same way MyMemento already does -
	/// every real game sets both during `GameBuilder.BuildGame`. A `JsonObject` (named keys) rather than
	/// a positional `JsonArray` - this is the outermost, whole-save shape a person is most likely to open
	/// and read, so readability wins over the array-only convention the nested sections still use.
	/// </summary>
	public JsonObject ToJson( ISerializationContext ctx ) => new JsonObject {
		["RoundNumber"] = RoundNumber,
		["Phase"] = (int)Phase,
		["Island"] = Island.ToJson(),
		["Tokens"] = Tokens.ToJson( ctx ),
		["InvaderDeck"] = InvaderDeck.ToJson(),
		["Fear"] = Fear.ToJson(),
		["MajorCards"] = MajorCards!.ToJson(),
		["MinorCards"] = MinorCards!.ToJson(),
		["BlightCard"] = BlightCard.ToJson( ctx ),
		["BlightCards"] = BlightCardsToJson( ctx ),
		["Spirits"] = new JsonArray( Spirits.Select( s => (JsonNode)s.ToJson( ctx ) ).ToArray() ),
		["TimePassesActions"] = TimePassesActionsToJson( ctx ),
		["PreInvaderPhaseActions"] = PreInvaderPhaseActionsToJson( ctx ),
		["PostInvaderPhaseActions"] = PostInvaderPhaseActionsToJson( ctx ),
		["ReminderCards"] = ReminderCardsToJson( ctx )
	};

	/// <summary>
	/// The restore driver: sequences every section above onto `this` in the only order that's actually
	/// safe, given the identity-resolution dependencies documented throughout this file.
	///
	/// Precondition: `this` must already be a normally-constructed GameState built the same way the
	/// original was (same boards/spirits/adversary/ShuffleNumber, e.g. via
	/// `GameConfiguration.BuildGame()`) - including having already run `Adversary.Init`/
	/// `GameState.Initialize`/`Adversary.AdjustPlacedTokens`, exactly like
	/// `Adversary_Tests.ReplayingInit_ThenWipingTokens_PreservesEngineWiring_...` does by hand. That
	/// replay-then-wipe ordering is what lets `Tokens_ForIsland.FromJson` make the JSON the sole source
	/// of truth for tokens/island-mods without losing engine wiring, and what
	/// `RavageEngine.ResolveAfterTokensRestored` re-points afterward for any reference-identity gap the
	/// wipe opens up (Russia L6's `RecordBlightAdded`). Everything else restores onto `this`'s own
	/// existing objects (Fear, InvaderDeck, each Spirit) rather than replacing them, preserving whatever
	/// event wiring/identity those objects' own construction already established.
	///
	/// Rules for any new state this has to cover:
	/// - Only valid at an action boundary: an action suspended in Spirit.Select is a Task, which can't
	///   be serialized.
	/// - Events and delegates (NewLogEntry, WinLossChecks, Spirit.EnergyCollected/SelectionMade) are
	///   wiring, not state. Normal construction re-establishes them; don't serialize them.
	/// - Replaying setup is only safe if setup doesn't capture live board state. France's
	///   Loss_SprawlingPlantations once did; the replay-then-wipe order above covers it, but check any
	///   new adversary or setup step for the same thing.
	/// - When one object is referenced from two places (a blight card that is also a pre-invader hook,
	///   a mod's own action factory in UsedActions), resolve both to the one live instance
	///   (ISerializationContext, IOwnedActionFactories) rather than deserializing a second copy.
	/// </summary>
	public void RestoreFromJson( JsonObject json, ISerializationContext ctx ) {
		RoundNumber = json["RoundNumber"]!.GetValue<int>();
		Phase = (Phase)json["Phase"]!.GetValue<int>();

		if( json["Island"] is JsonArray island ) // (a save from before the island was saved has none)
			RestoreIslandFromJson( island );
		Tokens_ForIsland.FromJson( Tokens, (JsonObject)json["Tokens"]!, ctx );
		InvaderDeck.Ravage.Engine.ResolveAfterTokensRestored( ctx );

		InvaderDeck.RestoreFromJson( (JsonObject)json["InvaderDeck"]! );
		Fear.RestoreFromJson( (JsonObject)json["Fear"]! );
		MajorCards!.RestoreFromJson( (JsonObject)json["MajorCards"]! );
		MinorCards!.RestoreFromJson( (JsonObject)json["MinorCards"]! );
		BlightCard = BlightCard.FromJson( (JsonArray)json["BlightCard"]!, ctx );
		RestoreBlightCardsFromJson( (JsonArray)json["BlightCards"]!, ctx );

		var spiritsJson = (JsonArray)json["Spirits"]!;
		for( int i = 0; i < Spirits.Length; ++i )
			Spirits[i].RestoreFromJson( (JsonObject)spiritsJson[i]!, ctx );

		RestoreTimePassesActionsFromJson( (JsonArray)json["TimePassesActions"]!, ctx );
		RestorePreInvaderPhaseActionsFromJson( (JsonArray)json["PreInvaderPhaseActions"]!, ctx );
		RestorePostInvaderPhaseActionsFromJson( (JsonArray)json["PostInvaderPhaseActions"]!, ctx );
		RestoreReminderCardsFromJson( (JsonArray)json["ReminderCards"]!, ctx );
	}

	/// <summary>
	/// The island's boards come before everything else: a power can add a board (Dream of the Untouched Land), and then neither a rollback
	/// (the game has a board that the save does not) nor a load onto a freshly built game (it lacks one that the save has) would match.
	/// When the boards are the ones the save has, they stay as they are (only the native terrain is put back). When some were added or
	/// taken away, only those are (the boards that stay keep whatever a power did to their lands). Only when the boards do not line up is
	/// the island built again as it was saved, boards in the same order, so a board is still found for the spirit with its number.
	/// </summary>
	void RestoreIslandFromJson( JsonArray json ) {
		string[] saved = [.. ( (JsonArray)json[0]! ).Select( b => ( (JsonArray)b! )[0]!.GetValue<string>() )];
		if( saved.SequenceEqual( Island.Boards.Select( b => b.Name ) ) || Island.TryChangeBoardsTo( json ) )
			Island.RestoreTerrainFromJson( (JsonArray)json[1]! );
		else
			Island = Island.FromJson( json );
		if( json.Count > 2 ) // (a save from before woven lands were saved has none)
			Island.RestoreWovenFromJson( (JsonArray)json[2]! );
	}

	#endregion

}
