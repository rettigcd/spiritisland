namespace SpiritIsland.Tests.Major;

public class UnrelentingGrowth_Tests {

	#region Restrict Presence Spaces

	[Trait( "Presence", "RestrictedSpace" )]
	[Trait( "SpecialRule", "OceanInPlay" )]
	[Fact]
	public void Ocean_CantPlacePresenceInland() {
		CantPlacePresenceHere( new Ocean(), "A8" );
	}

	[Trait( "Presence", "RestrictedSpace" )]
	[Trait( "SpecialRule", "HomeOfTheIslandsHeart" )]
	[Fact]
	public void Lure_CantPlacePresenceOnCoast() {
		CantPlacePresenceHere( new LureOfTheDeepWilderness(), "A1" );
	}

	[Trait( "Presence", "RestrictedSpace" )]
	[Trait( "SpecialRule", VolcanoLoomingHigh.MountainHome )]
	[Fact]
	public void Volcano_CanOnlyBePlaceInMountains() {
		CantPlacePresenceHere( new VolcanoLoomingHigh(), "A5" );
	}

	static void CantPlacePresenceHere( Spirit spirit, string restrictedSpace ) {

		var gs = new SoloGameState(spirit);

		var space = gs.Tokens[gs.Board.Spaces.Single( s => s.Label == restrictedSpace )];

		// Given: presence on board
		gs.Spirit.Given_IsOn( space, 2 );
		space.Init( Token.Blight, 0 );

		//  And: 2 destroyed presence
		gs.Spirit.Presence.Destroyed.Count = 2;

		//  When: Card played
		var task = UnrelentingGrowth.ActAsync( spirit.Target(spirit) );

		if( task.IsCompleted ) return; // ocean has no options - so it completes

		// Then: we should not be able to pick restricted space
		gs.Spirit.Portal.Next.FormatOptions().ShouldNotContain(restrictedSpace);
	}

	#endregion

	#region What the card does (solo: the target is the playing spirit)

	const string WherePrompt = "Where would you like to place your presence?";
	const string Threshold = "3 sun,3 plant";

	static (SoloGameState gs, Spirit spirit, Space hub, Space landInRange) NewGame( bool thresholdMet ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.InitMinorDeck();
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 3 );
		Space landInRange = hub.Adjacent_Existing.First( s => !s.SpaceSpec.IsOcean );
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( Threshold ) )
				spirit.Elements[el] = count;
		return (gs, spirit, hub, landInRange);
	}

	static Task When_Playing( Spirit spirit, Action<VirtualUser> userActions )
		=> PlayAsync( spirit ).AwaitUser( userActions ).ShouldComplete( "Unrelenting Growth" );

	static async Task PlayAsync( Spirit spirit ) {
		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		await UnrelentingGrowth.ActAsync( spirit.Target( spirit ) );
	}

	static void PlacesPresence( VirtualUser user, Space land ) {
		user.NextDecision.HasPrompt( WherePrompt ).Choose( land.SpaceSpec.Label );
		user.NextDecision.HasPrompt( Prompts.SelectPresenceTo() ).ChooseFirst();
		user.NextDecision.HasPrompt( Prompts.SelectPresenceTo() ).ChooseFirst();
	}

	[Fact]
	public async Task Adds2Presence_And1Wilds_ToALandInRange1() {
		var (_, spirit, _, land) = NewGame( thresholdMet: false );
		int presence = land[spirit.Presence.Token];
		int wilds = land.Wilds.Count;

		await When_Playing( spirit, user => PlacesPresence( user, land ) );

		land[spirit.Presence.Token].ShouldBe( presence + 2 );
		land.Wilds.Count.ShouldBe( wilds + 1 );
	}

	[Fact]
	public async Task WithoutTheThreshold_NoExtraWilds_NoBlightRemoved_AndNoCard() {
		var (_, spirit, _, land) = NewGame( thresholdMet: false );
		land.Init( Token.Blight, 1 );
		int hand = spirit.Hand.Count;

		await When_Playing( spirit, user => PlacesPresence( user, land ) );

		land.Blight.Count.ShouldBe( 1 );
		land.Wilds.Count.ShouldBe( 1 );
		spirit.Hand.Count.ShouldBe( hand );
	}

	[Fact]
	public async Task WithTheThreshold_AddsAnotherWilds_RemovesBlight_AndGainsAPowerCard() {
		var (_, spirit, _, land) = NewGame( thresholdMet: true );
		land.Init( Token.Blight, 1 );
		int hand = spirit.Hand.Count;

		await When_Playing( spirit, user => {
			PlacesPresence( user, land );
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
		} );

		land.Wilds.Count.ShouldBe( 2 );
		land.Blight.Count.ShouldBe( 0 );
		spirit.Hand.Count.ShouldBe( hand + 1 );
	}

	[Fact]
	public async Task WithTheThreshold_AndNoBlight_StillAddsTheWildsAndGivesTheCard() {
		var (_, spirit, _, land) = NewGame( thresholdMet: true );
		int hand = spirit.Hand.Count;

		await When_Playing( spirit, user => {
			PlacesPresence( user, land );
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
		} );

		land.Wilds.Count.ShouldBe( 2 );
		spirit.Hand.Count.ShouldBe( hand + 1 );
	}

	#endregion What the card does (solo: the target is the playing spirit)


}
