#nullable enable
using SpiritIsland.SelfPlay;

namespace SpiritIsland.Tests.SelfPlay;

/// <summary> The self-play runner (docs/self-play/plan.md) and the official score it reports. Games are played one at a time. </summary>
public class SelfPlay_Tests {

	static readonly Setup River = new( RiverSurges.Name, "A", null, 0 );

	[Fact]
	public void Score_Victory_FollowsTheRulesReference() {
		// 5 x 3 + 10 + 2 x 4 cards left + 6 dahan - 2 blight
		GameScore.Calc( victory: true, difficulty: 3, invaderCardsInDeck: 4, invaderCardsOut: 8, dahan: 6, blight: 2, players: 1 )
			.Total.ShouldBe( 15 + 10 + 8 + 6 - 2 );
	}

	[Fact]
	public void Score_Defeat_CountsCardsDrawn_NotCardsLeft() {
		// 2 x 3 + 8 cards out + 6 dahan - 2 blight
		GameScore.Calc( victory: false, difficulty: 3, invaderCardsInDeck: 4, invaderCardsOut: 8, dahan: 6, blight: 2, players: 1 )
			.Total.ShouldBe( 6 + 8 + 6 - 2 );
	}

	[Fact]
	public void Score_DahanAndBlight_ArePerPlayer_RoundedDown() {
		// 7 dahan / 2 players = 3; 5 blight / 2 players = 2
		GameScore.Calc( victory: false, difficulty: 0, invaderCardsInDeck: 0, invaderCardsOut: 5, dahan: 7, blight: 5, players: 2 )
			.Total.ShouldBe( 5 + 3 - 2 );
	}

	[Fact]
	public void PlayOne_RecordsAFinishedGame_WithItsScore() {
		GameRecord r = GameRunner.PlayOne( River, "random", gameSeed: 3, agentSeed: 3 );

		r.Error.ShouldBeNull();
		r.Finished.ShouldBeTrue();
		r.Cause.ShouldNotBeEmpty();
		r.Rounds.ShouldBeGreaterThan( 0 );
		r.Decisions.ShouldBeGreaterThan( 0 );
		(r.InvaderCardsInDeck + r.InvaderCardsOut).ShouldBe( 12 ); // the standard deck: 3 + 4 + 5
		r.Score.ShouldBe( GameScore.Calc( r.Won, r.Difficulty, r.InvaderCardsInDeck, r.InvaderCardsOut, r.Dahan, r.Blight, 1 ).Total );
	}

	[Fact]
	public void Lookahead_ReportsHowManyOfItsDecisionsMattered() {
		GameRecord r = GameRunner.PlayOne( River, "look:2:rules3:1", gameSeed: 2, agentSeed: 2 );

		r.Error.ShouldBeNull();
		r.Searched.ShouldBeGreaterThan( 0 );
		r.Mattered.ShouldBeInRange( 0, r.Searched );
	}

	[Fact]
	public void PlayOne_SameSeeds_SameGame() {
		GameRecord a = GameRunner.PlayOne( River, "random", 5, 5 );
		GameRecord b = GameRunner.PlayOne( River, "random", 5, 5 );
		(b with { Ms = a.Ms }).ShouldBe( a );
	}

	[Fact]
	public void PlayOne_WithAdversary_RecordsDifficulty() {
		GameRecord r = GameRunner.PlayOne( River with { Adversary = "England", Level = 2 }, "random", 1, 1 );
		r.Finished.ShouldBeTrue();
		r.Difficulty.ShouldBeGreaterThan( 0 );
	}

	[Fact]
	public void Wilson_NoWinsIn200_UpperBoundNear2Percent() {
		var (lo, hi) = Summary.Wilson( 0, 200 );
		lo.ShouldBe( 0 );
		hi.ShouldBe( 0.0188, 0.0005 );
	}

	[Fact]
	public void Csv_QuotesFieldsWithCommasAndQuotes() {
		var r = new GameRecord( River, "random", 1, 1, "Error", "a, \"b\"", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, "line1\nline2" );
		string csv = r.ToCsv();
		csv.ShouldContain( "\"a, \"\"b\"\"\"" );
		csv.ShouldNotContain( "\n" );
		csv.Split( ',' ).Length.ShouldBeGreaterThanOrEqualTo( GameRecord.Header.Split( ',' ).Length );
	}

	[Fact]
	public void CauseGroup_FoldsBlightCardNames() {
		Summary.CauseGroup( "Blighted Island-All Things Weaken" ).ShouldBe( "Blighted Island" );
		Summary.CauseGroup( "Ember-Eyed Behemoth is Destroyed" ).ShouldBe( "Ember-Eyed Behemoth is Destroyed" );
	}

	#region Search

	static GameState NewGame( int seed = 1 ) {
		var gs = SpiritIsland.Agent.GameSetup.Build( new SpiritIsland.Agent.NewGameRequest( RiverSurges.Name, "A", seed ) );
		gs.Initialize();
		return gs;
	}

	[Fact]
	public void Reshuffle_KeepsEachInvaderStageInPlace_AndTheSameCards() {
		GameState gs = NewGame();
		InvaderCard[] before = [.. gs.InvaderDeck.UnrevealedCards];

		gs.InvaderDeck.ShuffleUnrevealed( new Random( 3 ) );

		InvaderCard[] after = [.. gs.InvaderDeck.UnrevealedCards];
		after.Select( c => c.InvaderStage ).ShouldBe( before.Select( c => c.InvaderStage ) );
		after.ShouldBe( before, ignoreOrder: true );
		after.ShouldNotBe( before ); // (seed 3 does move them)
	}

	[Fact]
	public void Reshuffle_PowerDeck_ChangesTheHiddenOrder_NotTheCards() {
		GameState real = NewGame(), copy = NewGame(); // same seed: same deck order
		int size = real.MinorCards!.PileCount;
		copy.MinorCards!.ShuffleUnseen( new Random( 5 ) );

		string[] realTop = [.. real.MinorCards.Flip( 4 ).Select( c => c.Title )];
		string[] copyTop = [.. copy.MinorCards.Flip( 4 ).Select( c => c.Title )];
		copyTop.ShouldNotBe( realTop );
		copy.MinorCards.PileCount.ShouldBe( size );
	}

	[Fact]
	public void Reshuffle_FearDeck_KeepsTheCount() {
		GameState gs = NewGame();
		int count = gs.Fear.Deck.Count;
		gs.Fear.ShuffleUnearned( new Random( 1 ) );
		gs.Fear.Deck.Count.ShouldBe( count );
	}

	[Fact]
	public void Payoff_AnyWin_BeatsAnyLoss_AndSurvivalLeadsALoss() {
		GameRecord Loss( int cardsOut, int fear, int dahan, int blight ) => new( River, "x", 1, 1, "Defeat", "", 0, 0, 0, cardsOut, dahan, blight, fear, 0, 0, 0, 0, 0, 0, null );
		GameRecord win = new( River, "x", 1, 1, "Victory", "", 0, -20, 0, 12, 0, 30, 0, 0, 0, 0, 0, 0, 0, null );

		Payoff.Of( win ).ShouldBeGreaterThan( Payoff.Of( Loss( 12, 9, 20, 0 ) ) );
		Payoff.Of( Loss( 6, 0, 0, 20 ) ).ShouldBeGreaterThan( Payoff.Of( Loss( 5, 9, 20, 0 ) ) ); // a round survived beats fear and Dahan
		Payoff.Of( Loss( 5, 1, 0, 20 ) ).ShouldBeGreaterThan( Payoff.Of( Loss( 5, 0, 20, 0 ) ) ); // a fear card beats Dahan minus Blight
		Payoff.Of( Loss( 5, 0, 4, 1 ) ).ShouldBeGreaterThan( Payoff.Of( Loss( 5, 0, 3, 1 ) ) );
		try {
			Payoff.Progress = true; // a fear card now weighs as much as a round
			Payoff.Of( Loss( 5, 2, 0, 20 ) ).ShouldBeGreaterThan( Payoff.Of( Loss( 6, 0, 20, 0 ) ) );
			Payoff.Of( win ).ShouldBeGreaterThan( Payoff.Of( Loss( 12, 9, 20, 0 ) ) );
		} finally { Payoff.Progress = false; }
	}

	[Fact]
	public void Rollout_LeavesTheRealGameAlone() {
		var game = new SpiritIsland.Agent.AgentGame( new SpiritIsland.Agent.NewGameRequest( RiverSurges.Name, "A", 2 ) );
		var d = game.GetDecision()!;
		string before = game.Save().ToJsonString();

		FlatMonteCarloPolicy.Rollout( game.Save(), d.Options[0], seed: 1 );

		game.Save().ToJsonString().ShouldBe( before );
		game.GetDecision()!.Version.ShouldBe( d.Version );
	}

	[Fact]
	public void RulesPolicy_FinishesGames() {
		foreach( string policy in new[] { "rules", "rules2", "rules3", "rules3+gather", "rules3+adverse+aim", "rules2+track+reclaim+site+threat+elements+gather" } )
			for( int seed = 1; seed <= 5; ++seed ) {
				GameRecord r = GameRunner.PlayOne( River, policy, seed, seed );
				r.Error.ShouldBeNull();
				r.Finished.ShouldBeTrue();
			}
	}

	[Fact]
	public void PowerMeter_WeighsBiggerCardsAndEarlierRounds() {
		PowerMeter.CardPoints( 0 ).ShouldBe( 1 );
		PowerMeter.CardPoints( 2 ).ShouldBe( 2 );
		PowerMeter.RoundWeight( 1 ).ShouldBeGreaterThan( PowerMeter.RoundWeight( 4 ) );
		PowerMeter.RoundWeight( PowerMeter.Rounds ).ShouldBe( 1 );

		GameRecord r = GameRunner.PlayOne( River, "rules3", 1, 1 );
		r.Powers.ShouldBeGreaterThan( 0 );
		r.Powers.ShouldBe( r.PowerCards + r.PowerTiers, 0.001 );
		r.PowersByRound.Split( ' ' ).Length.ShouldBe( PowerMeter.Rounds );
	}

	[Theory]
	[InlineData( "Select space to Build", true, false )]
	[InlineData( "Select space to Replace 1 town with a city or Replace 1 explorer with 1 town", true, false )]
	[InlineData( "Select invader to upgrade", true, false )]
	[InlineData( "Select space to Add 1 Town  Add 1 City", true, false )]
	[InlineData( "Select space to Add 1 Strife.", false, true )]
	[InlineData( "Select space to 1 damage to Invaders", false, true )]
	[InlineData( "Select space to Add 1 Wilds.", false, false )]
	[InlineData( "Select space to Add 1 blight", false, false )]
	[InlineData( "Select space to Destroy 1 Presence", false, false )]
	public void RulesPolicy_SortsLandPrompts( string prompt, bool forTheInvaders, bool aimsAtInvaders ) {
		RulesPolicy.ForTheInvaders( prompt ).ShouldBe( forTheInvaders );
		RulesPolicy.AimsAtInvaders( prompt ).ShouldBe( aimsAtInvaders );
	}

	[Fact]
	public void OpeningSearch_FindsLines_AndScoresThePolicysOwn() {
		var lines = new OpeningSearch( rollouts: 1, beam: 2, finalRollouts: 2, rolloutPolicy: "rules2" ).Search( River, 1 );
		lines.Count( l => l.IsOwn ).ShouldBe( 1 );
		lines.Count.ShouldBeGreaterThan( 1 );
		lines.ShouldAllBe( l => l.Rollouts == 2 && l.Picks.Length > 0 );
		lines.Where( l => !l.IsOwn ).ShouldAllBe( l => l.Picks[0].StartsWith( "Place Presence" ) || l.Picks[0].StartsWith( "Reclaim" ) || l.Picks[0].StartsWith( "Gain" ) );
		lines.Select( l => l.Mean ).ShouldBeInOrder( SortDirection.Descending );
		OpeningSearch.Abstract( "2 energy => A4" ).ShouldBe( "2 energy" );
		OpeningSearch.Abstract( "Place Presence(1) (group: Place Presence(1) / Place Presence(1)) [2]" ).ShouldBe( "Place Presence(1) (group: Place Presence(1) / Place Presence(1))" );
	}

	[Fact]
	public void OpeningSearch_Only_KeepsToTheStrategy() {
		var only = new System.Text.RegularExpressions.Regex( @"^Place Presence\(1\) \(group|cardplay" );
		var lines = new OpeningSearch( rollouts: 1, beam: 2, finalRollouts: 1, rolloutPolicy: "rules2" ) { Only = only }.Search( River, 1 );
		foreach( OpeningResult line in lines.Where( l => !l.IsOwn ) ) {
			line.Picks[0].ShouldStartWith( "Place Presence(1) (group" );
			line.Picks.Where( p => p.Contains( " => " ) ).ShouldAllBe( p => p.Contains( "cardplay" ) );
		}
	}

	[Fact]
	public void PolicyNames_MakeTheRightSearch() {
		Policies.Create( "mc:4", 1 ).ShouldBeOfType<FlatMonteCarloPolicy>().Halving.ShouldBeFalse();
		var sh = Policies.Create( "sh:4:rules", 1 ).ShouldBeOfType<FlatMonteCarloPolicy>();
		sh.Halving.ShouldBeTrue();
		sh.RolloutPolicy.ShouldBe( "rules" );
		Policies.Create( "mc:4:rules2", 1 ).ShouldBeOfType<FlatMonteCarloPolicy>().RolloutPolicy.ShouldBe( "rules2" );
		Policies.Create( "mc:4:rules3", 1 ).ShouldBeOfType<FlatMonteCarloPolicy>().RolloutPolicy.ShouldBe( "rules3" );
		Should.Throw<ArgumentException>( () => Policies.Create( "rules2+nonsense", 1 ) );
		SpiritProfiles.For( RiverSurges.Name ).ShouldBe( ["track", "reclaim", "site", "blight"], ignoreOrder: true );
		Should.Throw<ArgumentException>( () => Policies.Create( "mc:4:mc", 1 ) );
	}

	#endregion
}
