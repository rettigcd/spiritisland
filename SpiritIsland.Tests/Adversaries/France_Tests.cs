namespace SpiritIsland.Tests.Adversaries;

public class France_Tests {

	[Fact]
	public async Task TimePasses_AdvancesRoundNumber(){
		// Testing this because Round # is how Slave Rebellion tracks when it is activated.
		var gs = new SoloGameState();

		for(int i=1;i<6;++i){
			gs.RoundNumber.ShouldBe(i);
			await gs.TriggerTimePasses();
		}

	}

	[Fact]
	public async Task Round4_TriggersMinorUprising(){
		// Given: France
		var gs = Given_FranceSolotGame(2);

		//   And: Round 4
		for(int i=0;i<3;++i) await gs.TriggerTimePasses();
		gs.RoundNumber.ShouldBe(4);

		// When: start Invader phase
		await InvaderPhase.ActAsync(gs).AwaitUser(u=>{
			// Then: user should be prompted to add strife to town.
			u.NextDecision.HasPrompt("Add strife to town").Choose("T@2 on A8");
		}).ShouldComplete();

	}

	[Fact]
	public async Task AfterRewind_EscalationStillWorks(){
		// Given: initialized card deck with France
		var gs = Given_FranceSolotGame(2);
		gs.Initialize();

		//   And: next card to Reveal has escalation
		var future = gs.InvaderDeck.UnrevealedCards;
		var card = future[0];
		while(!card.TriggersEscalation){
			future.RemoveAt(0);
			card = future[0];
		}
		
		//  And: saved game
		object memento = ((IHaveMemento)gs).Memento;

		//   And: Triggered Escalation
		await ExploreTriggersEscalation(gs);

		//  When: restore game
		((IHaveMemento)gs).Memento = memento;

		//  Then: Triggered Escalation (AGAIN)
		await ExploreTriggersEscalation(gs);

	}
	static Task ExploreTriggersEscalation(GameState gs) => InvaderPhase.ActAsync(gs).AwaitUser(u=>{
		u.NextDecision.HasPrompt("Select space to Add 1 Blight if Town/City. Add Town otherwise.").Choose("A8");
	});

	[Fact]
	public void Level6_SetupExplore_AddsAnExplorerToTheLowestLandWithout() {
		// Found by the self-play runner: setup's Explore is waited on, not awaited, so Persistent Explorers' prompt for a
		// land was never answered and building the game hung. During setup the lowest-numbered land without one gets it.
		GameState level5 = Given_FranceSolotGame(5);
		var build6 = Task.Run( () => Given_FranceSolotGame(6) );
		build6.Wait( 10_000 ).ShouldBeTrue( "building a France level 6 game hung" );
		GameState level6 = build6.Result;

		int Explorers( GameState gs, SpaceSpec s ) => gs.Tokens[s].Sum( Human.Explorer );
		SpaceSpec[] lands = [.. level5.Island.Boards[0].Spaces.Where( s => !s.IsOcean )];
		SpaceSpec lowestWithout = lands.First( s => Explorers( level5, s ) == 0 );
		foreach( SpaceSpec land in lands )
			Explorers( level6, land ).ShouldBe( Explorers( level5, land ) + (land == lowestWithout ? 1 : 0), land.Label );
	}

	static GameState Given_FranceSolotGame(int level) => Given_FranceLevel(level).ConfigBoards("A").ConfigSpirits(Keeper.Name).BuildGame();
	static GameConfiguration Given_FranceLevel( int level ) => new GameConfiguration{ ShuffleNumber=1 }.ConfigAdversary( France.Name, level );
}
