namespace SpiritIsland.Tests.Major;

/// <summary>
/// Solo-game behaviour of Transform to a Murderous Darkness. Playing solo, the target is the playing spirit. The target
/// may choose one of its Sacred Sites: replace all its presence there with Badlands (the presence leave the game), push
/// any number of those Badlands, 3 Fear, 3 Damage per presence replaced. With 3 Moon, 2 Fire, 2 Air: 1 Damage in an
/// adjacent land, twice.
/// </summary>
public class TransformToAMurderousDarkness_Tests {

	const string Threshold = "3 moon,2 fire,2 air";
	const string SitePrompt = "Replace presence with badlands";
	static string PushPrompt( int remaining ) => $"Push up to ({remaining})";
	const string ThresholdPrompt = "Activate Element Threshold?";
	const string AdjacentPrompt = "1 damage";
	const string DamagePrompt = "Damage (1 remaining)";

	/// <summary> A spirit with a Sacred Site (2 presence) on the hub, and 1 presence far away so it is not the last. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub) NewGame( bool thresholdMet = false ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 2 );
		gs.Board[8].ScopeSpace.Init( spirit.Presence.Token, 1 );
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( Threshold ) )
				spirit.Elements[el] = count;
		return (gs, spirit, hub);
	}

	static Task When_Playing( Spirit spirit, Action<VirtualUser> userActions )
		=> PlayAsync( spirit ).AwaitUser( userActions ).ShouldComplete( "Transform to a Murderous Darkness" );

	static async Task PlayAsync( Spirit spirit ) {
		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		await TransformToAMurderousDarkness.ActAsync( spirit.Target( spirit ) );
	}

	static int TotalFear( GameState gs ) => gs.Fear.ActivatedCards.Count * 4 + gs.Fear.EarnedFear;

	static int Badlands( Space space ) => space.Sum( Token.Badlands );

	[Fact]
	public async Task WithoutASacredSite_NothingHappens() {
		var (gs, spirit, hub) = NewGame();
		hub.Init( spirit.Presence.Token, 0 ); // no Sacred Site anywhere: 1 presence on the island
		int fear = TotalFear( gs );

		await When_Playing( spirit, _ => { } );

		TotalFear( gs ).ShouldBe( fear );
		hub[spirit.Presence.Token].ShouldBe( 0 );
		Badlands( hub ).ShouldBe( 0 );
	}

	[Fact]
	public async Task ReplacesAllPresenceInTheSacredSiteWithBadlands() {
		var (_, spirit, hub) = NewGame();

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( SitePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PushPrompt( 2 ) ).Choose( "Done" );
		} );

		hub[spirit.Presence.Token].ShouldBe( 0 );
		Badlands( hub ).ShouldBe( 2 );
	}

	[Fact]
	public async Task TheReplacedPresence_LeaveTheGame_TheyAreNotPutInTheDestroyedPile() {
		var (_, spirit, _) = NewGame();
		int destroyed = spirit.Presence.Destroyed.Count;

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( SitePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PushPrompt( 2 ) ).Choose( "Done" );
		} );

		spirit.Presence.Destroyed.Count.ShouldBe( destroyed );
	}

	[Fact]
	public async Task Adds3Fear() {
		var (gs, spirit, _) = NewGame();
		int fear = TotalFear( gs );

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( SitePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PushPrompt( 2 ) ).Choose( "Done" );
		} );

		TotalFear( gs ).ShouldBe( fear + 3 );
	}

	[Fact]
	public async Task TheBadlandsCanBePushed_ToAdjacentLands() {
		var (_, spirit, hub) = NewGame();

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( SitePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PushPrompt( 2 ) ).ChooseFirst();
			user.NextDecision.HasPrompt( PushPrompt( 1 ) ).Choose( "Done" );
		} );

		Badlands( hub ).ShouldBe( 1 );
		hub.Adjacent_Existing.Sum( Badlands ).ShouldBe( 1 );
	}

	[Fact]
	public async Task Deals3DamagePerPresenceReplaced_ToInvadersInTheLand() {
		var (_, spirit, hub) = NewGame();
		hub.Given_HasTokens( "1C@3,1T@2,1E@1" ); // 6 health in all: 2 presence * 3 damage (plus 1 for each Badlands left in the land)

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( SitePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PushPrompt( 2 ) ).Choose( "Done" );
			// 3 damage per presence replaced (6), plus 1 for each Badlands left in the land (2): 8 hits, each kills part of 6 health
			for( int remaining = 8; 3 <= remaining; --remaining )
				user.NextDecision.HasPrompt( $"Damage ({remaining} remaining)" ).ChooseFirst();
		} );

		hub.InvaderTotal().ShouldBe( 0 );
	}

	[Fact]
	public async Task WithTheThreshold_Does1DamageInAnAdjacentLand_Twice() {
		var (_, spirit, hub) = NewGame( thresholdMet: true );
		Space[] adjacent = [.. hub.Adjacent_Existing.Take( 2 )];
		foreach( Space a in adjacent )
			a.Given_HasTokens( "2E@1" );

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( SitePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PushPrompt( 2 ) ).Choose( "Done" );
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( AdjacentPrompt ).Choose( adjacent[0].SpaceSpec.Label );
			user.NextDecision.HasPrompt( DamagePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( AdjacentPrompt ).Choose( adjacent[1].SpaceSpec.Label );
			user.NextDecision.HasPrompt( DamagePrompt ).ChooseFirst();
		} );

		adjacent.Select( a => a.InvaderTotal() ).ShouldBe( [1, 1] ); // 1 damage in each
	}

	[Fact]
	public async Task WithoutTheThreshold_NoAdjacentDamage() {
		var (_, spirit, hub) = NewGame( thresholdMet: false );
		Space adjacent = hub.Adjacent_Existing.First();
		adjacent.Given_HasTokens( "2E@1" );

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( SitePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PushPrompt( 2 ) ).Choose( "Done" );
		} );

		adjacent.InvaderTotal().ShouldBe( 2 );
	}


}
