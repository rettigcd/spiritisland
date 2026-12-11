namespace SpiritIsland.Tests.Core;

/// <summary> Bugs that were found by reading or by testing more than one spirit, each with the test that shows it. </summary>
public class FixedBugs_Tests {

	/// <summary> Answers every decision of the spirits with its first option until the task is finished. Returns the prompts, in order. </summary>
	static async Task<List<string>> AnswerFirst( Task task, params Spirit[] spirits ) {
		var prompts = new List<string>();
		var waited = System.Diagnostics.Stopwatch.StartNew();
		while( !task.IsCompleted ) {
			if( 10 < waited.Elapsed.TotalSeconds ) throw new TimeoutException( "stuck, after: " + string.Join( " | ", prompts ) );
			foreach( Spirit spirit in spirits )
				if( spirit.Portal.WaitForNext( 10 ) ) {
					IDecision decision = spirit.Portal.Next!;
					prompts.Add( decision.Prompt );
					spirit.Portal.Choose( decision, decision.Options[0] );
				}
		}
		await task;
		return prompts;
	}

	static (SoloGameState gs, Spirit spirit, Space land) OneSpiritWithALand( string tokens ) {
		var gs = new SoloGameState();
		Space land = gs.Tokens[gs.Board[5]];
		land.Given_HasTokens( tokens );
		return (gs, gs.Spirit, land);
	}

	/// <summary> Found by the self-play runner (River, seed 44): Dream of the Untouched Land added a second board to a solo game,
	/// and every "each board" effect after it (the fear card Overseas Trade Seems Safer) failed looking for that board's spirit. </summary>
	[Fact]
	public async Task ABoardAddedToASoloGame_IsActedForByTheSpirit() {
		var gs = new SoloGameState();
		Board added = BoardFactory.Build( "B", gs.Island.AvailableConnections()[0] );
		gs.Island.AddBoard( added.Sides[0], gs.Island.Boards[0].Sides[0] );
		await using ActionScope scope = await ActionScope.Start( ActionCategory.Default );

		gs.Island.Boards.Length.ShouldBe( 2 );
		gs.Island.Boards[1].FindSpirit().ShouldBe( gs.Spirit );
	}

	/// <summary> Found by the self-play runner (Eyes Watch, Nerves Fray with Panic in play): while Strife lowers Health, adding
	/// Strife to a damaged Town made the replacement arrive already dead, and the engine refused to place it. It is destroyed. </summary>
	[Fact]
	public async Task StrifeLoweringHealth_DestroysADamagedInvaderThatGainsStrife() {
		var (gs, _, land) = OneSpiritWithALand( "1T@1,1C@3" );
		await using ActionScope scope = await ActionScope.Start( ActionCategory.Fear );
		await ReduceHealthByStrife.Init( gs ); // "Invaders have -1 Health per Strife"

		await land.Add1StrifeToAsync( land.HumanOfTag( Human.Town ).Single() ).ShouldComplete( "strife" );

		land.Sum( Human.Town ).ShouldBe( 0 );
		land.Sum( Human.City ).ShouldBe( 1 );
	}

	[Fact]
	public async Task LayPathsTheyCannotHelpButWalk_Tier1_BuildsOneQuotaForAllTheKinds_AndPushes() {
		// (it used to set the selector's Quota once for each kind, and the second one threw "Cannot set Quota twice")
		var (_, spirit, land) = OneSpiritWithALand( "4E@1,2D@2" );

		List<string> prompts = await AnswerFirst( FeatherAndFlame.LayPathsTheyCannotHelpButWalk.Option1( spirit.Target( land ) ), spirit );

		prompts.ShouldNotBeEmpty(); // it asked what to push
		( land.SumAny( Human.Explorer ) + land.SumAny( Human.Dahan ) ).ShouldBeLessThan( 6 ); // and something was pushed out
	}

	[Fact]
	public async Task KeepWatchForNewIncursions_AsksOnceAboutTheFirstInvaderAdded_ThenNotAgain() {
		// (it used to return when it had NOT been used, so it never asked and never damaged)
		var (_, spirit, land) = OneSpiritWithALand( "2D@2" );
		land.Adjust( new NatureIncarnate.KeepWatchForNewIncursions.DamageNewInvadersOnce( spirit ), 1 );

		List<string> prompts = await AnswerFirst( land.AddDefaultAsync( Human.Explorer, 1, AddReason.Explore ), spirit ); // "Yes, Damage them!" is first

		prompts.Count.ShouldBe( 1 );
		prompts[0].ShouldStartWith( "Keep Watch" );
		land.SumAny( Human.Explorer ).ShouldBe( 0 ); // the Dahan damaged it: 1 Health, destroyed

		Task second = land.AddDefaultAsync( Human.Explorer, 1, AddReason.Explore ); // once this turn: nobody is asked
		( await Task.WhenAny( second, Task.Delay( 1000 ) ) ).ShouldBe( second );
		land.SumAny( Human.Explorer ).ShouldBe( 1 );
	}

	[Fact]
	public async Task FearPushesInvaders_WhenTheActionHasNoOwner_AsksTheSpiritOfTheLandsBoard() {
		// (fear that comes from the Invader phase has no owner: the mod used to read it as not null)
		var (gs, spirit, land) = OneSpiritWithALand( "2E@1" );
		land.Init( new Basegame.FearPushesInvaders(), 1 );

		async Task InvaderActionThatGeneratesFear() {
			await using ActionScope scope = await ActionScope.Start( ActionCategory.Invader );
			await gs.Fear.AddOnSpace( land, 1, FearType.Direct );
		} // (the mod pushes at the end of the action)
		List<string> prompts = await AnswerFirst( InvaderActionThatGeneratesFear(), spirit );

		prompts.ShouldContain( p => p.Contains( "Push Invader" ) );
		land.SumAny( Human.Explorer ).ShouldBe( 1 ); // 1 fear pushed 1 Explorer
	}

	[Fact]
	public async Task DrawTowardsAConsumingVoid_DoesNotFail_WhenASpiritHasNoPresenceInTheLand() {
		// (it destroyed 1 Presence of each Spirit in the land, and destroying one that is not there threw)
		GameState gs = new GameConfiguration { ShuffleNumber = 1 }.ConfigSpirits( VitalStrength.Name, RiverSurges.Name ).ConfigBoards( "A", "B" ).BuildGame();
		ActionScope.Initialize( gs.RootScope );
		Spirit first = gs.Spirits[0], second = gs.Spirits[1];
		Space land = first.Presence.Lands.First();
		land[second.Presence.Token].ShouldBe( 0 );

		await AnswerFirst( JaggedEarth.DrawTowardsAConsumingVoid.ActAsync( first.Target( land ) ), first, second ); // (it throws without the fix)
	}
}
