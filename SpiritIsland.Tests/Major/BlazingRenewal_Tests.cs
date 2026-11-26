namespace SpiritIsland.Tests.Major;

public class BlazingRenewal_Tests {

	#region Restrict Presence Spaces

	[Trait( "Presence", "RestrictedSpace" )]
	[Trait( "SpecialRule", "OceanInPlay" )]
	[Fact]
	public Task Ocean_CantPlacePresenceInland() {
		return CantPlacePresenceHere( new Ocean(), "A8" );
	}

	[Trait( "Presence", "RestrictedSpace" )]
	[Trait( "SpecialRule", "HomeOfTheIslandsHeart" )]
	[Fact]
	public Task Lure_CantPlacePresenceOnCoast() {
		return CantPlacePresenceHere( new LureOfTheDeepWilderness(), "A1" );
	}

	[Trait( "Presence", "RestrictedSpace" )]
	[Trait( "SpecialRule", VolcanoLoomingHigh.MountainHome )]
	[Fact]
	public Task Volcano_CanOnlyBePlaceInMountains() {
		return CantPlacePresenceHere( new VolcanoLoomingHigh(), "A5" );
	}

	static Task CantPlacePresenceHere( Spirit spirit, string restrictedSpace ) {

		var gs = new SoloGameState(spirit, Boards.A);
		Space space = gs.Board.Spaces.Single( s=>s.Label==restrictedSpace).ScopeSpace;

		// Given: presence on board
		spirit.Given_IsOn( space, 2 );
		space.Init( Token.Blight, 0 );

		//  And: 2 destroyed presence
		spirit.Presence.Destroyed.Count = 2;

		//  When: Card played
		return BlazingRenewal.ActAsync( spirit.Target(spirit) ).AwaitUser(u => {
			// Then: we should not be able to pick restricted space
			spirit.Portal.Next.FormatOptions().ShouldNotContain(restrictedSpace);
			u.NextDecision.HasPrompt("Place 2 Destroyed Presence").ChooseFirst();
		}).ShouldComplete();
	}

	#endregion

	#region What the card does (solo: the target is the playing spirit)

	const string PlacePrompt = "Place 2 Destroyed Presence";
	const string ThresholdPrompt = "Activate Element Threshold?";

	/// <summary> A spirit with presence on the hub, which has a Town, a City and an Explorer; 2 Destroyed Presence. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub) NewGame( bool thresholdMet ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		hub.Given_HasTokens( "1T@2,1C@3,1E@1" );
		spirit.Presence.Destroyed.Count = 2;
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( "3 fire,3 earth,2 plant" ) )
				spirit.Elements[el] = count;
		return (gs, spirit, hub);
	}

	[Fact]
	public async Task TheTarget_Adds2DestroyedPresenceToOneLand_And2DamageToEachTownAndCityThere() {
		var (_, spirit, hub) = NewGame( thresholdMet: false );

		await TwoSpiritGame.Play( spirit, () => BlazingRenewal.ActAsync( spirit.Target( spirit ) ),
			user => user.NextDecision.HasPrompt( PlacePrompt ).Choose( "Destroyed Presence => A5" ) );

		spirit.Presence.Destroyed.Count.ShouldBe( 0 );
		hub[spirit.Presence.Token].ShouldBe( 3 );
		hub.Sum( Human.Town ).ShouldBe( 0 ); // 2 Damage kills the Town
		hub.Summary.ShouldContain( "1C@1" ); // the City (3 health) is left with 1
		hub.Summary.ShouldContain( "1E@1" ); // an Explorer is not a Town or City
	}

	[Fact]
	public async Task WithTheThreshold_ThereIsAlso4DamageInThatLand() {
		var (_, spirit, hub) = NewGame( thresholdMet: true );

		await TwoSpiritGame.Play( spirit, () => BlazingRenewal.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( PlacePrompt ).Choose( "Destroyed Presence => A5" );
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( "Damage (4 remaining)" ).ChooseFirst();
			user.NextDecision.HasPrompt( "Damage (3 remaining)" ).ChooseFirst();
		} );

		hub.InvaderTotal().ShouldBe( 0 ); // the damaged City and the Explorer are dead
	}

	[Fact]
	public async Task WhenNoPresenceCanBeAdded_ThereIsNoDamage() {
		var (_, spirit, hub) = NewGame( thresholdMet: false );
		spirit.Presence.Destroyed.Count = 0;

		await TwoSpiritGame.Play( spirit, () => BlazingRenewal.ActAsync( spirit.Target( spirit ) ) );

		hub.Sum( Human.Town ).ShouldBe( 1 );
		hub.Summary.ShouldContain( "1C@3" );
	}

	#endregion What the card does (solo: the target is the playing spirit)


}
