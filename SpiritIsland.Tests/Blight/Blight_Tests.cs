using SpiritIsland.Log;

namespace SpiritIsland.Tests.Blight;

public class Blight_Tests {

	[Trait("Blight","AllThingsWeaken")]
	[Fact]
	public async Task AllThingsWeaken_DoesNothingToBlightGoingBackOnTheCard() {
		var spirit = new LightningsSwiftStrike();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.BlightCard = new InvadersFindTheLandToTheirLiking();
		gs.Initialize();
		gs.BlightCard.InitBlight( 2 );
		gs.AddIslandMod( new SpiritIsland.JaggedEarth.DestroyerOfBeastsAndPresence() );
		await using ActionScope action = await ActionScope.Start( ActionCategory.Invader );

		// the card is not a land: this must not try to destroy presence next to it
		await gs.BlightCard.ReturnBlight( 1 ).ShouldComplete( "Returning blight to the card" );
	}

	[Trait("Blight","FlipCard")]
	[Fact]
	public async Task Taking3Blight_FlipsCard() {
		GameState gs = new SoloGameState(/*new RiverSurges(), Board.BuildBoardD()*/); // Neither
		Task<IslandBlighted> waitForBlightedIsland = gs.WatchForBlightedIsland();
		gs.BlightCard = new InvadersFindTheLandToTheirLiking();
		gs.Initialize();

		// Given:
		gs.BlightCard.InitBlight(3);
		gs.BlightCard.CardFlipped.ShouldBeFalse();

		// When: Taking Blight from Card
		await gs.BlightCard.TakeBlight(3).AwaitUser( async (u) => {
			(await waitForBlightedIsland).Card.Text.ShouldBe( "Invaders Find the Land to Their Liking" );
		} ).ShouldComplete("Taking Blight From Card");

		// Then:
		gs.BlightCard.CardFlipped.ShouldBeTrue();

	}

	[Trait("Blight","FlipCard")]
	[Fact]
	public async Task DrawingTheNextBlightCard_FinishesItsEffect_BeforeTheActionThatCausedItEnds() {
		// Given: a spirit with presence on the island
		var spirit = new LightningsSwiftStrike();
		var gs = new SoloGameState( spirit, Boards.A );
		Space space = ActionScope.Current.Spaces.Single( x => x.Label == "A5" );
		spirit.Given_IsOn( space );
		//   And: the blight card is a Still-Healthy one, already flipped, with 1 blight left on it
		gs.BlightCard = new InvadersFindTheLandToTheirLiking();
		gs.Initialize();
		gs.BlightCard.CardFlipped = true;
		gs.BlightCard.InitBlight( 1 );
		//   And: the next card's effect makes the spirit destroy presence, which waits on the player
		gs.BlightCards.Insert( 0, new ErosionOfWill() );
		//   And: an Invader action is under way
		await using ActionScope invaderAction = await ActionScope.Start( ActionCategory.Invader );

		// When: it adds the last blight, which draws the next card
		Task adding = space.Blight.AddAsync( 1 );
		await adding.AwaitUser( user => {
			var prompt = user.NextDecision.HasPrompt( "Select Presence to Destroy" );
			// Then: the add is still waiting on the new card's effect, so the Invader action can't end (and close its scope) yet.
			//       (Not awaiting the new card let it finish early, leaving the card's scope open: Error SI01.)
			adding.IsCompleted.ShouldBeFalse( "adding the blight finished while the new card's effect was still waiting on the player" );
			prompt.ChooseFirst();
		} ).ShouldComplete();

		//   And: afterwards the new card is in play and its scope is closed
		gs.BlightCard.ShouldBeOfType<ErosionOfWill>();
		ActionScope.Current.ShouldBeSameAs( invaderAction );
		spirit.Presence.Destroyed.Count.ShouldBe( 1 );
	}

	[Fact]
	public async Task TwoBlight_TriggerBlightedIslandOnce(){
		var gs = new SoloGameState(Boards.C); // Board
		Task<IslandBlighted> waitForBlightedIsland = gs.WatchForBlightedIsland();

		// Given: Blight Card will be "Promising Farmlands" (this card is easy to test...)
		gs.BlightCard = new PromisingFarmlands();
		gs.Initialize();

		//   And: We are on our last blight
		gs.BlightCard.InitBlight(1);

		//   And: Next ravage is Coastal
		gs.InvaderDeck.Ravage.Cards.Add( InvaderCard.Stage2Costal() );

		//   And: Blight will Trigger on 2 Spaces.   (Town/City on C1/C2)
		gs.Board[1].Given_InitSummary("1T@2");
		gs.Board[2].Given_InitSummary("1C@3");
		gs.Board[3].Given_InitSummary("");

		//  When: Ravaging causes 2 blights
		await InvaderPhase.ActAsync(gs).AwaitUser(async user=>{

			//  Then: "Promising Farmlands" triggers ONLY ONCE
			(await waitForBlightedIsland).Card.Text.ShouldBe("Promising Farmlands");
			user.NextDecision.HasPrompt("Select space to Add 1 Town  Add 1 City").HasOptions("C4,C5,C6,C8").Choose("C4");

		}).ShouldComplete("Invader Phase");

		// And: we have blight on both 1 & 2
		gs.Board[1].ScopeSpace.Blight.Count.ShouldBe(1);
		gs.Board[2].ScopeSpace.Blight.Count.ShouldBe(1);
	}

}