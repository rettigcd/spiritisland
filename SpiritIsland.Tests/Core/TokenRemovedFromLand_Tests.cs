namespace SpiritIsland.Tests.Core;

/// <summary> Pieces destroyed or removed from a land are logged, so a saved game says where they went. </summary>
public class TokenRemovedFromLand_Tests {

	[Fact]
	public async Task DestroyingByDamage_IsLogged() {
		var (gameState, space, log) = Setup( "1T@2" );
		await using ActionScope actionScope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, gameState.Spirits[0] );

		await space.Invaders.ApplyDamageTo1( 2, StdTokens.Town );

		Messages( log ).ShouldBe( ["A5: T@2 destroyed"] );
	}

	[Fact]
	public async Task DestroyingSeveral_IsLogged_WithTheCount() {
		var (gameState, space, log) = Setup( "2E@1" );
		await using ActionScope actionScope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, gameState.Spirits[0] );

		await space.Destroy( StdTokens.Explorer, 2 );

		Messages( log ).ShouldBe( ["A5: 2 E@1 destroyed"] );
	}

	[Fact]
	public async Task Removing_IsLogged() {
		var (gameState, space, log) = Setup( "1C@3" );
		await using ActionScope actionScope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, gameState.Spirits[0] );

		await space.Invaders.Remove( StdTokens.City, 1 );

		Messages( log ).ShouldBe( ["A5: C@3 removed"] );
	}

	[Fact]
	public async Task MovingAndPresence_AreNotLoggedHere() {
		var (gameState, space, log) = Setup( "1E@1" );
		Spirit spirit = gameState.Spirits[0];
		spirit.Given_IsOn( space );
		spirit.Given_IsOn( ActionScope.Current.Spaces.Single( x => x.Label == "A6" ) ); // a 2nd presence, so destroying one does not lose the game
		await using ActionScope actionScope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );

		await space.Destroy( spirit.Presence.Token, 1 ); // has its own entry
		await new SpaceToken( space, StdTokens.Explorer ).MoveToAsync( ActionScope.Current.Spaces.Single( x => x.Label == "A6" ) );

		Messages( log ).ShouldBeEmpty();
	}

	static (SoloGameState, Space, List<Log.ILogEntry>) Setup( string pieces ) {
		var gameState = new SoloGameState( new LightningsSwiftStrike(), Boards.A );
		Space space = ActionScope.Current.Spaces.Single( x => x.Label == "A5" );
		space.Given_InitSummary( pieces );
		var log = new List<Log.ILogEntry>();
		gameState.NewLogEntry += log.Add;
		return (gameState, space, log);
	}

	static string[] Messages( List<Log.ILogEntry> log ) => [.. log.OfType<Log.TokenRemovedFromLand>().Select( e => e.Msg( Log.LogLevel.Info ) )];
}
