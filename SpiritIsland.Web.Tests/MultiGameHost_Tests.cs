using SpiritIsland.Basegame;
using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;
using SpiritIsland.Web.Multi;

namespace SpiritIsland.Web.Tests;

/// <summary>
/// Step 1 of docs/web-multi-player/plan.md: the host that loads a multiplayer game for each call, runs it, and saves it again.
/// The games are played through the stepwise calls (<c>SubmitAsync</c>) the way a client would, always taking the first option.
/// </summary>
public sealed class MultiGameHost_Tests( Xunit.Abstractions.ITestOutputHelper output ) : IDisposable {

	readonly string _dir = Path.Combine( Path.GetTempPath(), "spiritisland-multi-tests-" + Guid.NewGuid().ToString( "N" ) );

	public void Dispose() { if( Directory.Exists( _dir ) ) Directory.Delete( _dir, recursive: true ); }

	static GameConfiguration TwoSpirits( int seed ) => new GameConfiguration { ShuffleNumber = seed }
		.ConfigSpirits( RiverSurges.Name, VitalStrength.Name ).ConfigBoards( "A", "B" );

	MultiGameHost NewHost( string name ) => new( new MultiGameFiles( Path.Combine( _dir, name ) ) );

	/// <summary> What one seat does when it is its turn: answer the questions waiting for it, then build and submit its first action. </summary>
	static async Task<string> TurnAsync( MultiplayerGame game, int seat ) {
		Spirit spirit = game.Spirits[seat];
		foreach( PendingQuestion question in game.QuestionsFor( spirit ) )
			await game.AnswerAsync( spirit, question.Id, 0 );

		PendingMenu menu = await game.AdvanceAsync( spirit );
		if( menu.Kind is MenuKind.Waiting or MenuKind.GameOver or MenuKind.Suspended ) return menu.Kind.ToString();

		string action = menu.Kind switch {
			MenuKind.Fast or MenuKind.Slow => MultiplayerGame.DoneAction,
			MenuKind.PlayCards => MultiplayerGame.PlayCardsAction,
			MenuKind.Invaders => game.NextInvaderAction!.Label,
			_ => menu.Options.Length == 0 ? MultiplayerGame.DoneAction : menu.Options[0].Title,
		};
		var picks = new List<string>();
		for( int attempt = 0; attempt < 60; ++attempt ) {
			SubmitResult result = await game.SubmitAsync( spirit, game.Version, action, picks );
			switch( result.Outcome ) {
				case SubmitOutcome.Incomplete:
					picks.Add( result.Next!.Options[0] );
					break;
				default:
					return $"{menu.Kind}:{result.Outcome}";
			}
		}
		throw new InvalidOperationException( $"{spirit.SpiritName} never finished '{action}'" );
	}

	/// <summary> Seats take turns, one call to the host each, as separate requests would. </summary>
	static async Task PlayAsync( MultiGameHost host, string id, int turns ) {
		int seats = host.Find( id )!.Seats.Length;
		for( int turn = 0; turn < turns; ++turn ) {
			string? what = await host.RunAsync( id, game => TurnAsync( game, turn % seats ) );
			what.ShouldNotBeNull();
			if( what == "GameOver" ) return;
		}
	}

	[Fact]
	public async Task ANewGame_IsSavedWithItsSeats() {
		MultiGameHost host = NewHost( "a" );

		MultiGameRecord record = await host.CreateAsync( TwoSpirits( 1 ), ["Ann", "Bo"] );

		MultiGameRecord found = host.Find( record.Id )!;
		found.Seats.Select( s => s.Name ).ShouldBe( ["Ann", "Bo"] );
		found.Seats[0].Token.ShouldNotBe( found.Seats[1].Token );
		found.Config.Spirits.ShouldBe( [RiverSurges.Name, VitalStrength.Name] );
		found.Version.ShouldBe( 0 );
		found.Over.ShouldBeFalse();
	}

	[Fact]
	public async Task ACall_SavesTheGame_SoTheNextCallAndANewHostSeeIt() {
		MultiGameHost host = NewHost( "a" );
		string id = ( await host.CreateAsync( TwoSpirits( 1 ), ["Ann", "Bo"] ) ).Id;

		await PlayAsync( host, id, 12 );
		int version = host.Find( id )!.Version;
		version.ShouldBeGreaterThan( 0 );

		// "a restart": a new host over the same files carries on from the saved game
		MultiGameHost restarted = new( new MultiGameFiles( Path.Combine( _dir, "a" ) ) );
		restarted.Find( id )!.Version.ShouldBe( version );
		await PlayAsync( restarted, id, 12 );
		restarted.Find( id )!.Version.ShouldBeGreaterThan( version );
	}

	[Fact]
	public async Task AGameThatIsNotThere_IsNull() {
		MultiGameHost host = NewHost( "a" );

		( await host.RunAsync( "nosuchgame", game => Task.FromResult( "x" ) ) ).ShouldBeNull();
		( await host.RunAsync( "../escape", game => Task.FromResult( "x" ) ) ).ShouldBeNull();
		host.Find( "nosuchgame" ).ShouldBeNull();
	}

	[Fact]
	public async Task SeveralGames_AtOnce_EachEndUpAsIfItWasPlayedAlone() {
		const int turns = 90;
		int[] seeds = [1, 2, 3, 4];

		// each game on its own
		var alone = new List<string>();
		foreach( int seed in seeds ) {
			MultiGameHost host = NewHost( "alone" + seed );
			string id = ( await host.CreateAsync( TwoSpirits( seed ), ["Ann", "Bo"] ) ).Id;
			await PlayAsync( host, id, turns );
			alone.Add( host.Find( id )!.Game.ToJsonString() );
		}

		// all of them at the same time, from different threads, through one host
		MultiGameHost together = NewHost( "together" );
		string[] ids = await Task.WhenAll( seeds.Select( async seed => ( await together.CreateAsync( TwoSpirits( seed ), ["Ann", "Bo"] ) ).Id ) );
		await Task.WhenAll( ids.Select( id => Task.Run( () => PlayAsync( together, id, turns ) ) ) );

		for( int i = 0; i < seeds.Length; ++i )
			together.Find( ids[i] )!.Game.ToJsonString().ShouldBe( alone[i], $"the game with seed {seeds[i]} is not the same when others run beside it" );
	}

	[Fact]
	public async Task CallsToOneGame_RunOneAtATime() {
		MultiGameHost host = NewHost( "a" );
		string id = ( await host.CreateAsync( TwoSpirits( 1 ), ["Ann", "Bo"] ) ).Id;
		int inside = 0, most = 0;

		await Task.WhenAll( Enumerable.Range( 0, 8 ).Select( _ => host.RunAsync( id, async game => {
			most = Math.Max( most, Interlocked.Increment( ref inside ) );
			await Task.Delay( 20 );
			Interlocked.Decrement( ref inside );
			return "x";
		} ) ) );

		most.ShouldBe( 1 );
	}

	[Fact]
	public async Task AQuestionWaitingForAnotherSpirit_SurvivesALoad_AndTheOwnerMayAnswerForItWhenItIsLate() {
		DateTimeOffset now = new( 2026, 1, 1, 12, 0, 0, TimeSpan.Zero );
		MultiGameHost host = NewHost( "a" );
		host.Clock = () => now;
		GameConfiguration config = new GameConfiguration { ShuffleNumber = 3 }.ConfigSpirits( NatureIncarnate.ToweringRootsOfTheJungle.Name, RiverSurges.Name ).ConfigBoards( "A", "B" );
		string id = ( await host.CreateAsync( config, ["Ann", "Bo"] ) ).Id;
		for( int turn = 0; turn < 200 && await host.RunAsync( id, g => Task.FromResult( g.Step.ToString() ) ) != "Slow"; ++turn )
			await host.RunAsync( id, game => TurnAsync( game, turn % 2 ) );

		// seat 0 has Boon of Resilient Power to use in Slow, aimed at River Surges, which has a Destroyed Presence to place
		await host.RunAsync( id, game => {
			Spirit roots = game.Spirits[0];
			PowerCard boon = PowerCard.ForDecorated( NatureIncarnate.BoonOfResilientPower.ActAsync );
			roots.Hand.Add( boon );
			roots.Energy = 5;
			roots.PlayCard( boon );
			game.Spirits[1].Presence.Destroyed.Count = 1;
			return Task.FromResult( "arranged" );
		} );
		SubmitResult submitted = ( await host.RunAsync( id, async game => {
			await game.AdvanceAsync( game.Spirits[0] );
			return await game.SubmitAsync( game.Spirits[0], game.Version, "Boon of Resilient Power", [RiverSurges.Name] );
		} ) )!;
		submitted.Outcome.ShouldBe( SubmitOutcome.WaitingForAnotherSpirit );
		// the owner can see what its action waits for, and when it may answer for the other spirit
		WaitingAction waiting = ( await host.RunAsync( id, game => Task.FromResult( game.WaitingActionOf( game.Spirits[0] )! ) ) )!;
		waiting.Seat.ShouldBe( 1 );
		waiting.ActionTitle.ShouldBe( "Boon of Resilient Power" );
		( waiting.AnswerableFrom - now ).ShouldBe( TimeSpan.FromMinutes( 2 ) );

		// a later call (the game is loaded again): the question is still there, for River, and not yet for seat 0 to answer
		int[] seen = ( await host.RunAsync( id, game => Task.FromResult( new[] {
			game.QuestionsFor( game.Spirits[1] ).Length, game.QuestionsFor( game.Spirits[0] ).Count( q => q.CanBeAnsweredByOwner ) } ) ) )!;
		int riverQuestions = seen[0];
		bool ownerMayAnswer = 0 < seen[1];
		riverQuestions.ShouldBe( 1 );
		ownerMayAnswer.ShouldBeFalse();

		// after the time allowed (2 minutes) seat 0 may answer for River, after yet another load
		now += TimeSpan.FromMinutes( 3 );
		int answerableByOwner = ( await host.RunAsync( id, game => Task.FromResult( new[] { game.QuestionsFor( game.Spirits[0] ).Count( q => q.CanBeAnsweredByOwner ) } ) ) )![0];
		answerableByOwner.ShouldBe( 1 );
	}

	[Fact]
	public async Task ATableCanBeRead_WhileItIsBeingSaved() {
		// (readers that do not hold the game's lock, such as the check of a seat's token, meet saves in progress)
		var files = new MultiGameFiles( Path.Combine( _dir, "a" ) );
		MultiGameHost host = new( files );
		MultiGameRecord record = await host.CreateAsync( TwoSpirits( 1 ), ["Ann", "Bo"] );
		using var stop = new CancellationTokenSource( TimeSpan.FromSeconds( 3 ) );

		Task writing = Task.Run( () => { while( !stop.IsCancellationRequested ) files.Write( record ); } );
		Task[] reading = [.. Enumerable.Range( 0, 4 ).Select( _ => Task.Run( () => {
			while( !stop.IsCancellationRequested ) files.Read( record.Id ).ShouldNotBeNull();
		} ) )];

		await Task.WhenAll( [writing, .. reading] ); // no read or write fails
	}

	[Fact]
	public async Task ALateGameCall_LoadsRunsAndSavesInWellUnderASecond() {
		MultiGameHost host = NewHost( "a" );
		string id = ( await host.CreateAsync( TwoSpirits( 2 ), ["Ann", "Bo"] ) ).Id;
		var times = new List<double>();
		for( int turn = 0; turn < 200; ++turn ) {
			var watch = System.Diagnostics.Stopwatch.StartNew();
			string? what = await host.RunAsync( id, game => TurnAsync( game, turn % 2 ) );
			watch.Stop();
			if( what == "GameOver" ) break;
			times.Add( watch.Elapsed.TotalMilliseconds );
		}
		times.Count.ShouldBeGreaterThan( 60 );
		double[] late = [.. times.Skip( times.Count / 2 ).Order()];
		output.WriteLine( $"{times.Count} calls; second half: median {late[late.Length / 2]:F0} ms, slowest {late[^1]:F0} ms; save file {new FileInfo( Path.Combine( _dir, "a", id + ".json" ) ).Length / 1024} KB" );
		late[late.Length / 2].ShouldBeLessThan( 1000 );
	}
}
