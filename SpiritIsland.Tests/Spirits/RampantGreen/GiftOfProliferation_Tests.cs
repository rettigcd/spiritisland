namespace SpiritIsland.Tests.Spirits.RampantGreen;

public class GiftOfProliferation_Tests {

	#region Restrict Presence Spaces

	[Trait( "Presence", "RestrictedSpace" )]
	[Trait( "SpecialRule", "OceanInPlay" )]
	[Fact]
	public async Task Ocean_CantPlacePresenceInland() {

		var gs = new SoloGameState(new Ocean());

		var nonPlacableSpace = gs.Tokens[ gs.Board[8] ];

		// Given: presence on board
		gs.Spirit.Given_IsOn( nonPlacableSpace, 2 );
		nonPlacableSpace.Init( Token.Blight, 0 );

		//  When: Card played
		await GiftOfProliferation.ActAsync( gs.Spirit.Target(gs.Spirit) ).AwaitUser( user => {
			// will not ask where to place because there is no valid place
		}).ShouldComplete();

	}

	[Trait( "Presence", "RestrictedSpace" )]
	[Trait( "SpecialRule", "HomeOfTheIslandsHeart" )]
	[Fact]
	public async Task Lure_CantPlacePresenceOnCoast() {
		var gs = new SoloGameState(new LureOfTheDeepWilderness());
		var spirit = gs.Spirit;

		var nonPlacableSpace = gs.Tokens[ gs.Board[1] ];

		// Given: presence on board
		spirit.Given_IsOn( nonPlacableSpace, 2 );
		nonPlacableSpace.Init( Token.Blight, 0 );

		//  When: Card played
		await GiftOfProliferation.ActAsync( spirit.Target(spirit) ).AwaitUser( user => {
			// Then: Does not contain coast/A1 as destination
			user.NextDecision.HasPrompt("Select Presence to place")
				.HasFromOptions("2 energy,2 cardplay,LotDW on A1")
				.ChooseFrom("2 energy")
				.HasToOptions("A4,A5,A6")
				.ChooseTo("A4");
			// will not ask where to place because there is no valid place
		} ).ShouldComplete();

	}

	[Trait( "Presence", "RestrictedSpace" )]
	[Trait( "SpecialRule", VolcanoLoomingHigh.MountainHome )]
	[Fact]
	public async Task Volcano_CanOnlyBePlaceInMountains() {
		var gs = new SoloGameState(new VolcanoLoomingHigh());
		var space = gs.Tokens[gs.Board[5]];

		// Given: presence on board
		var spirit = gs.Spirit;
		spirit.Given_IsOn( space, 2 );
		space.Init( Token.Blight, 0 );

		//  When: Card played
		await GiftOfProliferation.ActAsync( spirit.Target(spirit) ).AwaitUser( user => {
			// Then: does not contain non-mountain(A5) presence
			user.NextDecision.HasPrompt("Select Presence to place")
				.HasFromOptions("2 energy,fire,VLH on A5")
				.ChooseFrom("2 energy")
				.HasToOptions("A1,A6")
				.ChooseTo("A1");
		} ).ShouldComplete();
	}

	#endregion

	#region What the card does

	[Fact]
	public async Task TheTarget_AddsOnePresence_UpTo1RangeFromItsPresence() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );

		Space land = hub.Adjacent_Existing.First( s => !s.SpaceSpec.IsOcean );
		int presence = land[spirit.Presence.Token];

		await GiftOfProliferation.ActAsync( spirit.Target( spirit ) ).AwaitUser( user => {
			user.NextDecision.HasPrompt( "Select Presence to place" )
				.ChooseFrom( "2 energy" )
				.ChooseTo( land.SpaceSpec.Label );
		} ).ShouldComplete();

		land[spirit.Presence.Token].ShouldBe( presence + 1 );
	}

	#endregion What the card does


}
