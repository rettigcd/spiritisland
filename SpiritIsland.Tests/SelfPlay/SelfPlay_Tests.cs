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
}
