using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Spirits.ToweringRoots;

/// <summary>
/// Boon of Resilient Power (Towering Roots): "Target Spirit may Add 1 Destroyed Presence to one of your lands. If you
/// Target yourself, gain a Major Power, Otherwise, target Spirit gains a Power Card." Slow, targets any spirit. Solo, the
/// target is the playing spirit.
/// </summary>
public class BoonOfResilientPower_Tests {

	const string PlacePrompt = "Place 1 Destroyed Presence";

	static (SoloGameState gs, Spirit spirit, Space hub) NewGame() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.InitMajorDeck();
		gs.InitMinorDeck();
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		spirit.Presence.Destroyed.Count = 1;
		return (gs, spirit, hub);
	}

	[Fact]
	public async Task TargetingYourself_AddsADestroyedPresenceToYourLand_AndGainsAMajorPower() {
		var (_, spirit, hub) = NewGame();
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => BoonOfResilientPower.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PlacePrompt ).ChooseFirst();
			user.SelectMajorPowerCard();
			user.SelectCardToForget(); // a Major Power means forgetting a card
		} );

		spirit.Presence.Destroyed.Count.ShouldBe( 0 );
		hub[spirit.Presence.Token].ShouldBe( 2 );
		spirit.Hand.Count.ShouldBe( hand ); // gained 1, forgot 1
	}

	[Fact]
	public async Task TheTarget_MayDeclineToAddTheDestroyedPresence_AndStillGainsTheMajorPower() {
		var (_, spirit, hub) = NewGame();
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => BoonOfResilientPower.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PlacePrompt ).Choose( "Done" );
			user.SelectMajorPowerCard();
			user.SelectCardToForget();
		} );

		spirit.Presence.Destroyed.Count.ShouldBe( 1 );
		hub[spirit.Presence.Token].ShouldBe( 1 );
		spirit.Hand.Count.ShouldBe( hand ); // gained 1, forgot 1
	}

	[Fact]
	public async Task WithoutADestroyedPresence_ThereIsNothingToAdd_AndTheMajorPowerIsStillGained() {
		var (_, spirit, hub) = NewGame();
		spirit.Presence.Destroyed.Count = 0;
		int hand = spirit.Hand.Count;

		await TwoSpiritGame.Play( spirit, () => BoonOfResilientPower.ActAsync( spirit.Target( spirit ) ), user => {
			user.SelectMajorPowerCard();
			user.SelectCardToForget();
		} );

		hub[spirit.Presence.Token].ShouldBe( 1 );
		spirit.Hand.Count.ShouldBe( hand );
	}


}
