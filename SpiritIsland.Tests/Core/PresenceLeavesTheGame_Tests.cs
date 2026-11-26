using SpiritIsland.BranchAndClaw;

namespace SpiritIsland.Tests.Core;

/// <summary>
/// Four effects take Presence out of the game: Transform to a Murderous Darkness and Call Forth Predators (Sharp Fangs)
/// replace it, and both Bargains (Bargains of Power and Protection, Bargain of Coursing Paths) remove it. Unlike
/// destroyed Presence it does not go to the Destroyed Presence pile, and it is not "destroyed" for effects that react
/// to that.
/// </summary>
public class PresenceLeavesTheGame_Tests {

	static (SoloGameState gs, Spirit spirit, Space land) NewGame( Spirit? spirit = null ) {
		spirit ??= new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space land = gs.Board[5].ScopeSpace;
		land.Init( spirit.Presence.Token, 2 );
		gs.Board[8].ScopeSpace.Init( spirit.Presence.Token, 1 ); // so the last presence is never the one that leaves
		spirit.Presence.Destroyed.Count = 0;
		return (gs, spirit, land);
	}

	static int OnIsland( Spirit spirit ) => spirit.Presence.Lands.Sum( s => s[spirit.Presence.Token] );

	[Fact]
	public async Task ReplacingPresence_WithTheLeaveTheGameReason_DoesNotPutItInTheDestroyedPile() {
		var (_, spirit, land) = NewGame();
		int beasts = land.Beasts.Count;

		await land.ReplaceAsync( spirit.Presence.Token, 1, Token.Beast, RemoveReason.RemoveFromGame );

		land[spirit.Presence.Token].ShouldBe( 1 );
		land.Beasts.Count.ShouldBe( beasts + 1 );
		spirit.Presence.Destroyed.Count.ShouldBe( 0 );
	}

	[Fact]
	public async Task ReplacingPresence_TheOrdinaryWay_StillGoesToTheDestroyedPile() {
		var (_, spirit, land) = NewGame();

		await land.ReplaceAsync( spirit.Presence.Token, 1, Token.Beast );

		spirit.Presence.Destroyed.Count.ShouldBe( 1 );
	}

	[Fact]
	public async Task CallForthPredators_ReplacesPresenceWithABeast_AndThePresenceLeavesTheGame() {
		var (_, spirit, land) = NewGame();
		land.Init( spirit.Presence.Token, 1 );
		int onIsland = OnIsland( spirit );
		int beasts = land.Beasts.Count;

		await new CallForthPredators().ActAsync( spirit ).AwaitUser( user =>
			user.NextDecision.HasPrompt( "Replace 1 Presence with 1 Beast" ).Choose( $"{( (IOption)spirit.Presence.Token ).Text} on {land.SpaceSpec.Label}" )
		).ShouldComplete( "Call Forth Predators" );

		land.Beasts.Count.ShouldBe( beasts + 1 );
		OnIsland( spirit ).ShouldBe( onIsland - 1 );
		spirit.Presence.Destroyed.Count.ShouldBe( 0 );
	}

	[Fact]
	public async Task TheBargain_RemovesPresenceFromTheIsland_AndItLeavesTheGame() {
		var (_, spirit, land) = NewGame();
		int onIsland = OnIsland( spirit );

		await spirit.PayPresenceForBargain( "3 sun,2 water,2 earth" ).AwaitUser( user =>
			user.NextDecision.HasPrompt( "Select presence to remove from game." ).Choose( $"{( (IOption)spirit.Presence.Token ).Text} on {land.SpaceSpec.Label}" )
		).ShouldComplete( "Bargain" );

		OnIsland( spirit ).ShouldBe( onIsland - 1 );
		spirit.Presence.Destroyed.Count.ShouldBe( 0 );
	}

	[Fact]
	public async Task TheBargain_WithTheThreshold_TakesPresenceFromTheTrack_NotTheDestroyedPile() {
		var (_, spirit, _) = NewGame();
		foreach( var (el, count) in ElementStrings.Parse( "3 sun,2 water,2 earth" ) )
			spirit.Elements[el] = count;
		int onIsland = OnIsland( spirit );

		await spirit.PayPresenceForBargain( "3 sun,2 water,2 earth" ).AwaitUser( user => {
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.NextDecision.HasPrompt( Prompts.SelectPresenceTo( "remove from game" ) ).ChooseFirst();
		} ).ShouldComplete( "Bargain" );

		OnIsland( spirit ).ShouldBe( onIsland ); // came from the track
		spirit.Presence.Destroyed.Count.ShouldBe( 0 );
	}

}
