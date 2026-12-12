namespace SpiritIsland.Tests.Core;

public class PresenceDestroyed_Tests {

	[Fact]
	public async Task DestroyingPresence_IsLogged_WithSpiritLandAndCount() {
		// Given: a spirit with Presence on a land
		var spirit = new LightningsSwiftStrike();
		var gameState = new SoloGameState( spirit, Boards.A );
		Space space = ActionScope.Current.Spaces.Single( x => x.Label == "A5" );
		spirit.Given_IsOn( space );
		spirit.Given_IsOn( ActionScope.Current.Spaces.Single( x => x.Label == "A6" ) ); // a 2nd presence, so destroying one does not lose the game
		var log = new List<Log.ILogEntry>();
		gameState.NewLogEntry += log.Add;
		await using ActionScope actionScope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );

		// When: that Presence is destroyed
		await space.Destroy( spirit.Presence.Token, 1 );

		// Then: a Presence-destroyed entry names the spirit, the land and how many
		string msg = log.OfType<Log.PresenceDestroyed>().Single().Msg( Log.LogLevel.Info );
		msg.ShouldContain( spirit.SpiritName );
		msg.ShouldContain( "A5" );
		msg.ShouldContain( "1 Presence destroyed" );
		spirit.Presence.Destroyed.Count.ShouldBe( 1 );
	}

	/// <summary> Cmd.ReturnUpToNDestroyedToTrack (Volcano's Powered by the Furnace of the Earth). Found by the self-play runner:
	/// it asked for as many as were destroyed (Max, not Min) and then moved the piece onto a track, which can't take one. </summary>
	[Fact]
	public async Task ReturningDestroyedPresence_UncoversATrackSlot() {
		var spirit = new LightningsSwiftStrike();
		var gameState = new SoloGameState( spirit, Boards.A );
		Space a5 = ActionScope.Current.Spaces.Single( x => x.Label == "A5" );
		spirit.Given_IsOn( a5, 3 );
		await spirit.Presence.Energy.Given_RevealedNextAsync(); // a slot to cover again
		await using ActionScope actionScope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		await a5.Destroy( spirit.Presence.Token, 2 );
		int revealed = spirit.Presence.Energy.Revealed.Count();

		await Cmd.ReturnUpToNDestroyedToTrack( 1 ).ActAsync( spirit ).AwaitUser( user => {
			user.NextDecision.HasPrompt( "Select Destination to return presence" ).ChooseFirst();
		} ).ShouldComplete();

		spirit.Presence.Destroyed.Count.ShouldBe( 1 ); // only 1 of the 2 returned
		spirit.Presence.Energy.Revealed.Count().ShouldBe( revealed - 1 );
	}

	[Fact]
	public async Task RemovingOtherTokens_DoesNotLogPresenceDestroyed() {
		var spirit = new LightningsSwiftStrike();
		var gameState = new SoloGameState( spirit, Boards.A );
		Space space = ActionScope.Current.Spaces.Single( x => x.Label == "A5" );
		spirit.Given_IsOn( space );
		space.Beasts.Init( 1 );
		var log = new List<Log.ILogEntry>();
		gameState.NewLogEntry += log.Add;
		await using ActionScope actionScope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );

		await space.Destroy( Token.Beast, 1 );

		log.OfType<Log.PresenceDestroyed>().ShouldBeEmpty();
	}
}
