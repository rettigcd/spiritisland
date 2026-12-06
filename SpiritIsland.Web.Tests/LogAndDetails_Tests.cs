using SpiritIsland.Web.Oracle;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Tests;

/// <summary> What the log shows, and the prompt wording that is spelled out. The log's whole path is in OracleEndpoint_Tests. </summary>
public class LogAndDetails_Tests {

	[Fact]
	public void AFearCardNotice_NamesTheTerrorLevelThatApplies_AndShowsOnlyThatLevelsText() {
		var card = new Basegame.AvoidTheDahan { ActivatedTerrorLevel = 2 };
		var notice = LogFilter.From( new Log.FearCardRevealed( card ) )!.Notice!;

		notice.Title.ShouldBe( $"Fear card: {card.Text} (Terror Level 2)" );
		notice.Body.ShouldBe( card.GetDescription( 2 ) );
		notice.Body.ShouldNotContain( card.GetDescription( 3 ) ); // (unless the two levels read the same)
	}

	[Fact]
	public void FearCards_TheBlightedIsland_AndCommandTheBeasts_AreNotices_ThatSurviveBeingSaved() {
		var beasts = LogFilter.From( new CommandBeasts( CommandBeasts.Stage2 ) )!;
		beasts.Notice!.Title.ShouldBe( "Command the Beasts" );
		beasts.Notice.Body.ShouldContain( CommandBeasts.Stage2 );
		LogFilter.From( new Log.Round( 2 ) )!.Notice.ShouldBeNull();

		var saved = new SpiritIsland.Web.Multi.TableLogLine( 4, 0, beasts.Kind, beasts.Text, "Invaders", Notice: beasts.Notice );
		SpiritIsland.Web.Multi.TableLogLine.FromJson( saved.ToJson() ).Notice.ShouldBe( beasts.Notice );
		SpiritIsland.Web.Multi.TableLogLine.FromJson( System.Text.Json.Nodes.JsonNode.Parse( """[1,0,"other","x","Growth",null,null]""" )! ).Notice.ShouldBeNull();
	}

	[Fact]
	public void ALogLine_KeepsItsMoveAndInvaderDetail_WhenSaved() {
		var line = new SpiritIsland.Web.Multi.TableLogLine( 3, 1, "move", "Dahan moved: A1 => A2", "Fast", new LogMoveView( "Dahan", "A1", "A2", 2 ) );
		SpiritIsland.Web.Multi.TableLogLine.FromJson( line.ToJson() ).ShouldBe( line );
		var built = line with { Move = null, Invader = new LogInvaderView( "build", "A3" ) };
		SpiritIsland.Web.Multi.TableLogLine.FromJson( built.ToJson() ).ShouldBe( built );
		// a line saved before there was any detail
		SpiritIsland.Web.Multi.TableLogLine.FromJson( System.Text.Json.Nodes.JsonNode.Parse( """[1,0,"other","x","Growth"]""" )! ).Move.ShouldBeNull();
		LogFilter.From( new Log.InvaderActionEntry( "A3: Town" ) )!.Invader.ShouldBe( new LogInvaderView( "build", "A3" ) );
		LogFilter.From( new Log.InvaderActionEntry( "A3: build stopped by Wilds" ) )!.Invader.ShouldBeNull();
	}

	[Fact]
	public void RoundsAndPhases_AreShown_AsPhaseLines() {
		LogFilter.From( new Log.Round( 2 ) ).ShouldBe( new LogLineView( "phase", "=== Round 2 ===" ) );
		LogFilter.From( new Log.Phase( Phase.Slow ) )!.Kind.ShouldBe( "phase" );
	}

	[Fact]
	public async Task ExploringOnTheCoast_NamesTheOceanAsWhereTheExplorerCameFrom() {
		GameState gs = GameSetup.Builder.BuildGame( GameSetup.Configure( new NewGameRequest( Basegame.RiverSurges.Name, "A", Seed: 1 ) ) );
		ActionScope.Initialize( gs.RootScope );
		foreach( Space space in ActionScope.Current.Spaces )
			foreach( HumanToken invader in space.HumanOfTag( TokenCategory.Invader ).ToArray() )
				space.Init( invader, 0 ); // no town or city anywhere: only the ocean can explore
		List<LogLineView> explored = [];
		gs.NewLogEntry += e => { if( LogFilter.From( e ) is { Invader.Action: "explore" } line ) explored.Add( line ); };

		foreach( Terrain terrain in new[] { Terrain.Mountain, Terrain.Jungle, Terrain.Wetland, Terrain.Sands } )
			await new ExploreEngine().ActivateCard( InvaderCard.Stage1( terrain ), gs );

		explored.ShouldNotBeEmpty();
		explored.ShouldAllBe( line => line.Invader!.Source == "A0" ); // (A0 is the ocean of board A)
		explored.ShouldAllBe( line => line.Text == $"{line.Invader!.Space}: Explorer (from A0)" );
	}

	[Fact]
	public async Task BuildingWhereThereAreNoInvaders_LogsEachLandOnItsOwnLine_LedByTheLand() {
		GameState gs = GameSetup.Builder.BuildGame( GameSetup.Configure( new NewGameRequest( Basegame.RiverSurges.Name, "A", Seed: 1 ) ) );
		ActionScope.Initialize( gs.RootScope );
		foreach( Space space in ActionScope.Current.Spaces )
			foreach( HumanToken invader in space.HumanOfTag( TokenCategory.Invader ).ToArray() )
				space.Init( invader, 0 ); // nothing on the board to build with
		List<string> said = [];
		gs.NewLogEntry += e => { if( e is Log.InvaderActionEntry entry ) said.Add( entry.Msg( Log.LogLevel.Info ) ); };

		await new BuildEngine().ActivateCard( InvaderCard.Stage1( Terrain.Mountain ) );

		string[] noBuilds = [.. said.Where( s => s.Contains( "no invaders" ) )];
		noBuilds.ShouldNotBeEmpty();
		noBuilds.ShouldAllBe( s => System.Text.RegularExpressions.Regex.IsMatch( s, "^[A-Z][0-9]+: No build due to no invaders$" ) );
	}

	[Fact]
	public void DebugDetail_IsNotShown() {
		LogFilter.From( new Log.Debug( "each token moved" ) ).ShouldBeNull();
	}

	[Fact]
	public void WhatThePlayerChose_AndFailures_AreNotShown() {
		LogFilter.From( new Log.ExceptionEntry( new InvalidOperationException( "x" ) ) ).ShouldBeNull();
	}

	[Fact]
	public void TheGameEnding_IsShown_AsBad() {
		LogFilter.From( new GameOverLogEntry( GameOverResult.Defeat, "Time runs out" ) )!.Kind.ShouldBe( "bad" );
	}

	[Fact]
	public void ConsoleUnderlines_AreLeftOut() {
		// The engine's "island blighted" message underlines words with a second line of ^ marks.
		string text = "Blighted Island => Some Card => Do a thing\r\n  ^^^^^^^^ ^^^^^^\r\n";

		LogFilter.From( new Said( text ) )!.Text.ShouldBe( "Blighted Island => Some Card => Do a thing" );
	}

	[Fact]
	public void MessagesOfSeveralLines_KeepTheirLines() {
		LogFilter.From( new Said( "first\nsecond  \n" ) )!.Text.ShouldBe( "first\nsecond" );
	}

	sealed class Said( string text ) : Log.ILogEntry {
		public Log.LogLevel Level => Log.LogLevel.Info;
		public string Msg( Log.LogLevel _ ) => text;
	}

	[Fact]
	public void PlayPowerCard_PromptIsSpelledOut() {
		PromptDetails.For( "Play power card ($3 / 2)" ).ShouldBe( "Energy: 3. Card plays left: 2." );
	}

	[Theory]
	[InlineData( "Select Growth" )]
	[InlineData( "Play power card" )]
	[InlineData( "Play power card ($x / 2)" )]
	public void OtherPrompts_HaveNoDetails( string prompt ) => PromptDetails.For( prompt ).ShouldBeNull();
}
