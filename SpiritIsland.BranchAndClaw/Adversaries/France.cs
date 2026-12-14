namespace SpiritIsland.BranchAndClaw;

public class France : AdversaryBuilder, IAdversaryBuilder {

	public const string Name = "France";

	public France() : base(Name) { }

	public override AdversaryLossCondition LossCondition => new Loss_SprawlingPlantations();

	public override AdversaryLevel[] Levels { get; } = [
		Esc_DemandForNewCashCrops,
		L1_FrontierExplorers,
		L2_SlaveLabor,
		L3_EarlyPlantation,
		L4_TriangleTrade,
		L5_SlowHealingEcosystem,
		L6_PersistentExplorers
	];

	#region Loss Condition - Sprawling Plantations

	public class Loss_SprawlingPlantations : AdversaryLossCondition {

		const string Name = "Sprawling Plantations";

		public Loss_SprawlingPlantations():base( Name+": Before Setup, return all but 7 Town per player to the box. Invaders win if you ever cannot place a Town." ){}

		public override void Init( GameState gs ) {
			_maxTownCount = CountTowns() + 7 * gs.Spirits.Length;
			gs.AddWinLossCheck( LoseWhenTooManyTowns );
		}

		void LoseWhenTooManyTowns( GameState gs ){
			// Before Setup, return all but 7 Town per player to the box.
			// Invaders win if you ever cannot place a Town.
			int townCount = CountTowns();
			if( _maxTownCount < townCount )
				GameOverException.Lost( Name+": {townCount} Towns on the board." );
		}

		static int CountTowns() => ActionScope.Current.Spaces_Unfiltered.Sum(s=>s.Sum(Human.Town));

		int _maxTownCount;

	}

	#endregion Loss Condition - Sprawling Plantations

	#region Escalation - Demand for New Cash Crops

	static AdversaryLevel Esc_DemandForNewCashCrops => new AdversaryLevel(0, 2 , 3,3,3, "Demand for New Cash Crops", 
		"After Exploring, on each board, pick a land of the shown terrain.  If it has Town/City, add 1 Blight. Otherwise, add 1 Town."
	).WithEscalation(DemandForNewCashCrops);

	public static async Task DemandForNewCashCrops( GameState gs ) {
		// After Exploring, on each board, pick a land of the shown terrain.
		// If it has Town / City, add 1 Blight.
		// Otherwise, add 1 Town

		await using var scope = await ActionScope.Start(ActionCategory.Adversary);
		await addTownOrBlight().On()
			.OneLandPerBoard().Which(Is.ExploreCardMatch)
			.ForEachBoard()
			.ActAsync(gs);

		static SpaceAction addTownOrBlight() => new SpaceAction("Add 1 Blight if Town/City. Add Town otherwise.", async ctx => {
			if(ctx.Space.HasAny(Human.Town_City))
				await ctx.Space.Blight.AddAsync(1);
			else
				await ctx.Space.AddDefaultAsync(Human.Town,1);
		} );

	}

	#endregion Escalation - Demand for New Cash Crops

	#region Level 1 - Frontier Explorers

	static AdversaryLevel L1_FrontierExplorers => new AdversaryLevel(1, 3, 3,3,3, "Frontier Explorers", 
		"Except during Setup: After Invaders successfullly Explore into a land which has no Town/City, add 1 Explorer there." 
	){
		AdjustFunc = (gs,adv) => {
			// Ajust occurs AFTER Setup. (I think)
			gs.InvaderDeck.Explore.Engine.ExploredSpace +=  ExploreTheFrontier;
		}
	};
	static async Task ExploreTheFrontier( Space ss ){
		if(!ss.HasAny(Human.Town_City))
			await ss.AddDefaultAsync(Human.Explorer,1, AddReason.Explore);
	}

	#endregion Level 1 - Frontier Explorers

	#region Level 2 - Slave Labor

	static AdversaryLevel L2_SlaveLabor => new AdversaryLevel(2, 5, 3,4,3, "Slave Labor", 
		"During Setup, put the 'Slave Rebellion' event under the top 3 cards of the Event Deck.  "+
		"After Invaders Buid in a land with 2 Explorer or more, replace all but 1 Explorer there with an equal number of Towns." 
	) {
		InitFunc = (gameState,adv) => {
			// During Setup, put the 'Slave Rebellion' event under the top 3 cards of the Event Deck.
			gameState.AddPreInvaderPhaseAction( new SlaveRebellion() );
			// After Invaders Buid in a land with 2 Explorer or more, replace all but 1 Explorer there with an equal number of Towns.
			gameState.InvaderDeck.Build.Engine.BuildComplete += SlaveLaborBuildAsync;
		}
	};

	static async Task SlaveLaborBuildAsync( Space space, HumanToken _ ) {
		// After Invaders Build in a land with 2 Explorer or more,
		// replace all but 1 Explorer there with an equal number of Town.

		int explorerCount = space.Sum( Human.Explorer );
		if(explorerCount < 2) return;

		// remove explorers
		int numToReplace = explorerCount - 1;
		while(0 < numToReplace) {
			var oldExplorer = space.HumanOfTag( Human.Explorer ).OrderByDescending( x => x.StrifeCount ).FirstOrDefault();
			if(oldExplorer is null) break; // should not happen
			TokenReplacedArgs replacement = await space.ReplaceHumanAsync( oldExplorer, Human.Town );

			// next
			numToReplace -= replacement.RemovedCount;
		}
	}

	internal class SlaveRebellion : IRunBeforeInvaderPhase {
		bool IRunBeforeInvaderPhase.RemoveAfterRun => false;
		async Task IRunBeforeInvaderPhase.BeforeInvaderPhase( GameState gameState) {

			// if we put it under 3 cards, it will be every 4th card.
			if(gameState.RoundNumber % 4 == 0){
				await using var actionScope = await ActionScope.Start( ActionCategory.Adversary );
				BaseCmd<BoardCtx> cmd = (gameState.InvaderDeck.InvaderStage < 3) ? SmallUprising : Rebellion;
				await cmd.ForEachBoard().ActAsync( gameState );
			}
		}

		// Stateless - reads gameState.RoundNumber/InvaderDeck.InvaderStage fresh each run.
		JsonArray IRunBeforeInvaderPhase.ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

		const string Tag = "SlaveRebellion";

		[ModuleInitializer]
		internal static void RegisterSerialization()
			=> PreInvaderPhaseActionRegistry.Register( Tag, ( json, ctx ) => new SlaveRebellion() );
	}

	static BaseCmd<BoardCtx> SmallUprising => new BaseCmd<BoardCtx>(
		"Add a strife to a town"
		, async boardCtx => {
			SpaceToken[] options = boardCtx.Board.FindTokens( Human.Town );
			var st = await boardCtx.Self.Select( new A.SpaceTokenDecision( "Add strife to town", options, Present.Always ) );
			if(st is not null)
				await st.Add1StrifeToAsync();
		} );

	static BaseCmd<BoardCtx> Rebellion => Cmd.Multiple<BoardCtx>(
		"Destory 1 town, add strife to any 2 Town/City, then invader takes 1 Damage per Strife it has",
		DestroyTown,
		Add2StrifeToCityOrTown,
		StrifedRavage.StrifedInvadersTakeDamagePerStrife
		// !!! Discard / Stop Slave Rebellion
	);

	static BaseCmd<BoardCtx> Add2StrifeToCityOrTown => new BaseCmd<BoardCtx>(
		"Add 2 strife to any city/town"
		, async boardCtx => {
			SpaceToken[] options = boardCtx.Board.FindTokens( Human.Town_City );
			for(int i = 0; i < 2; ++i) {
				var st = await boardCtx.SelectAsync( new A.SpaceTokenDecision( $"Add strife ({i+1} of 2)", options, Present.Always ) );
				if(st is not null)
					await st.Add1StrifeToAsync();
			}
		} );

	static BaseCmd<BoardCtx> DestroyTown => new BaseCmd<BoardCtx>(
		"Destroy a town"
		, async boardCtx => {
			SpaceToken[] options = boardCtx.Board.FindTokens( Human.Town );
			var st = await boardCtx.SelectAsync( new A.SpaceTokenDecision( "Destory a town", options, Present.Always ) );
			if(st is not null)
				await st.Space.Destroy( st.Token, 1 );
		} );


	#endregion Level 2 - Slave Labor

	#region Level 3 - Early Plantation

	static AdversaryLevel L3_EarlyPlantation => new AdversaryLevel(3, 7, 4,4,3, "Early Plantation", 
		"During Setup, on each board add 1 Town to the highest-numbered land without Town.  Add 1 Town to land #1." ) {
		InitFunc = (gameState,_) => {
			// During Setup, on each board
			foreach(var board in gameState.Island.Boards) {
				// add 1 Town to the highest-numbered land without Town.
				var highLandWithoutTown = board.Spaces.Cast<SingleSpaceSpec>().Where( s => s.StartUpCounts.Towns == 0 ).Last();
				highLandWithoutTown.ScopeSpace.Setup( Human.Town, 1 );
				// Add 1 Town to land #1.
				board[1].ScopeSpace.Setup( Human.Town, 1 );
			}
		}
	};

	#endregion Level 3 - Early Plantation

	#region Level 4 - Triangle Trade

	static AdversaryLevel L4_TriangleTrade => new AdversaryLevel(4, 8, 4,4,4, "Triangle Trade",  
		"Whenever Invaders Build a Coastal City, add 1 Town to the adjacent land with the fewest Town." 
	){
		InitFunc = (gameState,adv) => {
			gameState.InvaderDeck.Build.Engine.BuildComplete += DoTriangleTrade;
		}
	};

	static async Task DoTriangleTrade( Space space, HumanToken built ) {
		// Whenever Invaders Build a Coastal City
		if( built.HasTag(Human.City) ) {
			// add 1 Town to the adjacent land with the fewest Town.
			var buildSpace = space.Adjacent
				.OrderBy( t => t.Sum( Human.Town ) )
				.First();
			await using var scope = await ActionScope.Start(ActionCategory.Adversary);
			await buildSpace.AddDefaultAsync( Human.Town, 1 );
		}
	}

	#endregion Level 4 - Triangle Trade

	#region Level 5 - Slow-Healing Ecosystem

	static AdversaryLevel L5_SlowHealingEcosystem => new AdversaryLevel(5, 9 , 4,5,4, "Slow-Healing Ecosystem",  
		"When you remove Blight from the board, put it here instead of onto the Blight Card. As soon as you have 3 Blight per player here, move it all back to the Blight Card." 
	) {
		InitFunc = (gameState,_) => {
			// When you remove Blight from the board, put it here instead of onto the Blight Card.
			// As soon as you have 3 Blight per player here, move it all back to the Blight Card.
			gameState.BlightCard.AddMod( new SlowBlightMod(gameState) );
		}
	};

	/// <summary>
	/// Added to Blight Card. 
	/// Intercepts blight being added to blight card.
	/// Batches into 3/player before adding to card.
	/// </summary>
	public class SlowBlightMod(GameState gs) : BaseModEntity, IModifyAddingToken, ISerializableSpaceEntity {
		public Task ModifyAddingAsync(AddingTokenArgs args) {
			// if this does not reach the flushing threshold
			if (_tokens.Count + args.Count < _flushThreshold ) {
				// store blight on France Panel as slow blight
				_tokens.Adjust(args.Count);
				args.Count = 0;
			} else {
				// we have reached the threshold
				// return slow blight to the card.
				args.Count += _tokens.Count;
				_tokens.Init(0);
			}
			return Task.CompletedTask;
		}
		readonly int _flushThreshold = gs.Spirits.Length * 3;
		readonly BlightTokenBinding _tokens = gs.Tokens[FrancePanel].Blight;
		static readonly FakeSpace FrancePanel = new FakeSpace("FranceAdversaryPanel"); // stores slow blight - !!! save to memento

		// No fields need capturing: _flushThreshold is always spirits.Length*3 (deterministic
		// from gs), and _tokens is a live view into the FrancePanel FakeSpace's own blight count -
		// that space's own data, serialized separately, not this mod's responsibility.
		JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

		const string Tag = "SlowBlightMod";

		[ModuleInitializer]
		internal static void RegisterSerialization()
			=> SpaceEntitySerialization.Register( Tag, ( json, ctx ) => new SlowBlightMod( GameState.Current ) );
	}

	#endregion Level 5 - Slow-Healing Ecosystem

	#region Level 6 - Persistent Explorers

	const string Level6_Title = "Persistent Explorers";
	static AdversaryLevel L6_PersistentExplorers => new AdversaryLevel(6, 10, 4,5,5, Level6_Title, 
		"After resolving an Explore Card, on each board add 1 Explorer to a land without any.  Fear Card effects never remove Explorer. If one would, you may instead Push that Explorer." 
	) {
		InitFunc = (gameState,_) => { 

			// After resolving an Explore Card, on each board add 1 Explorer to a land without any.
			var addExplorer = Cmd.AddHuman(1,Human.Explorer,$" ({Level6_Title})").To()
				.OneLandPerBoard().Which( Has.No(Human.Explorer) )
				.ForEachBoard();
			gameState.InvaderDeck.Explore.Engine.ExploreForCardComplete += gs => gs.InSetupExplore
				? AddExplorerToLowestLandsAsync( gs ) // setup's Explore can't prompt (it hung game creation)
				: addExplorer.ActAsync( gs );

			// Fear Card effects never remove Explorer. If one would, you may instead Push that Explorer.
			gameState.AddIslandMod( new FranceFearPushesExplorers() );
		}
	};

	/// <summary> Setup's Explore: on each board, the lowest-numbered land without Explorers gets one, with no prompt. </summary>
	static async Task AddExplorerToLowestLandsAsync( GameState gs ) {
		foreach( Board board in gs.Island.Boards ) {
			Space? land = board.Spaces
				.Where( s => !s.IsOcean )
				.Select( s => gs.Tokens[s] )
				.FirstOrDefault( s => !s.Has( Human.Explorer ) );
			if( land is not null )
				await land.AddDefaultAsync( Human.Explorer, 1 );
		}
	}

	#endregion Level 6 - Persistent Explorers

}
