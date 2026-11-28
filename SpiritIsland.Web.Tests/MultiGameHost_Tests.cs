using SpiritIsland.Basegame;
using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;
using SpiritIsland.Web.Multi;

namespace SpiritIsland.Web.Tests;

/// <summary>
/// Step 1 of docs/web-multi-player/plan.md: the host that loads a multiplayer game for each call, runs it, and saves it again.
/// The games are played through the stepwise calls (<c>SubmitAsync</c>) the way a client would, always taking the first option.
/// </summary>
public sealed class MultiGameHost_Tests : IDisposable {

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
}
