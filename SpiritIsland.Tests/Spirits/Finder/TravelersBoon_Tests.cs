using SpiritIsland.FeatherAndFlame;

namespace SpiritIsland.Tests.Spirits.Finder;

/// <summary>
/// Traveler's Boon (Finder, Fast, targets another spirit): "Target spirit moves up to 3 of their Presence to one of your
/// lands. They may move up to 1 Invader, 1 Dahan and 1 Beasts along with their Presence. (Total, not for each Presence.)"
/// Solo, the target is the playing spirit. The come-along pieces must be in a land a Presence moved from.
/// </summary>
public class TravelersBoon_Tests {

	const string DestinationPrompt = "Move up to 3 of your presence to:";

	static (SoloGameState gs, Spirit spirit, Space a3, Space a4) NewGame() {
		var gs = new SoloGameState();
		var spirit = gs.Spirit;
		foreach( Space s in spirit.Presence.Lands.ToArray() ) s.Init( spirit.Presence.Token, 0 );
		Space a3 = gs.Island.Boards[0][3].ScopeSpace;
		Space a4 = gs.Island.Boards[0][4].ScopeSpace;
		a3.Init( spirit.Presence.Token, 1 );
		a4.Init( spirit.Presence.Token, 1 );
		return (gs, spirit, a3, a4);
	}

	static Task Play( Spirit spirit, Action<VirtualUser> answers )
		=> TwoSpiritGame.Play( spirit, () => TravelersBoon.ActAsync( spirit.Target( spirit ) ), answers );

	[Fact]
	public async Task MovesPresence_AndBringsAnInvaderAndADahanFromTheLandItLeft() {
		var (_, spirit, a3, a4) = NewGame();
		a4.Given_HasTokens( "2D@2,2E@1" );

		await Play( spirit, user => {
			user.NextDecision.HasPrompt( DestinationPrompt ).Choose( "A3" );
			user.NextDecision.HasPrompt( "Move up to (2)" ).Choose( "TS on A4 => A3" );
			user.NextDecision.HasPrompt( "Bring up to (2)" ).Choose( "D@2 on A4 => A3" );
			user.NextDecision.HasPrompt( "Bring up to (1)" ).Choose( "E@1 on A4 => A3" );
		} );

		a3[spirit.Presence.Token].ShouldBe( 2 );
		a4[spirit.Presence.Token].ShouldBe( 0 );
		a3.Summary.ShouldBe( "1D@2,1E@1,2TS" ); // 1 Dahan and 1 Explorer came along (total, not each)
		a4.Summary.ShouldBe( "1D@2,1E@1" );
	}

	[Fact]
	public async Task NothingComesAlong_FromALandNoPresenceLeft() {
		var (gs, spirit, a3, a4) = NewGame();
		Space a5 = gs.Island.Boards[0][5].ScopeSpace;
		a5.Given_HasTokens( "2D@2" );

		await Play( spirit, user => {
			user.NextDecision.HasPrompt( DestinationPrompt ).Choose( "A3" );
			user.NextDecision.HasPrompt( "Move up to (2)" ).Choose( "TS on A4 => A3" );
		} ); // nothing at A4 to bring, so it is not offered

		a5.Summary.ShouldBe( "2D@2" );
	}

	[Fact]
	public async Task MayMoveNothing() {
		var (_, spirit, a3, a4) = NewGame();
		a4.Given_HasTokens( "1D@2" );

		await Play( spirit, user => {
			user.NextDecision.HasPrompt( DestinationPrompt ).Choose( "A3" );
			user.NextDecision.HasPrompt( "Move up to (2)" ).Choose( "Done" );
		} );

		a3[spirit.Presence.Token].ShouldBe( 1 );
		a4[spirit.Presence.Token].ShouldBe( 1 );
		a4.Summary.ShouldBe( "1D@2,1TS" );
	}


}
