namespace SpiritIsland.Tests.Major;

/// <summary>
/// Solo-game behaviour of Solidify Echoes of Majesty Past. Playing solo, the target is the playing spirit. Choose one of
/// target Spirit's lands: in it and each adjacent land, Defend 3. They add 1 Destroyed Presence to each adjacent land and
/// skip up to 1 Invader Action at each. With 2 sun, 2 moon, 2 earth: they either Reclaim 1 Power Card or re-gain a Unique
/// Power they previously forgot, and may play it by paying its cost.
/// </summary>
public class SolidifyEchoesOfMajestyPast_Tests {

	const string Threshold = "2 sun,2 moon,2 earth";
	const string HubPrompt = "Select Central Hub";
	const string PlacePrompt = "Place Destroyed Presence and Skip up to 1 Invader action";

	/// <summary> A real spirit (it has unique cards). Its only presence is on the hub. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub) NewGame( bool thresholdMet, int destroyedPresence ) {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		spirit.Presence.Destroyed.Count = destroyedPresence;
		spirit.Energy = 20;
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( Threshold ) )
				spirit.Elements[el] = count;
		return (gs, spirit, hub);
	}

	static Task When_Playing( Spirit spirit, Action<VirtualUser> userActions )
		=> PlayAsync( spirit ).AwaitUser( userActions ).ShouldComplete( "Solidify Echoes" );

	static async Task PlayAsync( Spirit spirit ) {
		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		await SolidifyEchoesOfMajestyPast.ActAsync( spirit.Target( spirit ) );
	}

	/// <summary> A card that costs something, so paying for it can be seen. </summary>
	static PowerCard CostlyCard( Spirit spirit ) => spirit.Hand.First( c => 0 < c.Cost );

	static int Skips( Space space ) => space.OfType<SkipAnyInvaderAction>().Sum( k => space[k] );

	#region Defend and place Destroyed Presence

	[Fact]
	public async Task DefendsTheHub_AndEachAdjacentLand_By3() {
		var (_, spirit, hub) = NewGame( thresholdMet: false, destroyedPresence: 0 );

		await When_Playing( spirit, user => user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst() );

		hub.Defend.Count.ShouldBe( 3 );
		foreach( Space adjacent in hub.Adjacent_Existing )
			adjacent.Defend.Count.ShouldBe( 3 );
	}

	[Fact]
	public async Task PlacesEachDestroyedPresenceInAnAdjacentLand_SkippingAnInvaderActionThere() {
		var (_, spirit, hub) = NewGame( thresholdMet: false, destroyedPresence: 2 );

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PlacePrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PlacePrompt ).ChooseFirst();
		} );

		spirit.Presence.Destroyed.Count.ShouldBe( 0 );
		Space[] placed = [.. hub.Adjacent_Existing.Where( s => 0 < s[spirit.Presence.Token] )];
		placed.Length.ShouldBe( 2 ); // 1 in each of 2 different lands
		placed.ShouldAllBe( s => s[spirit.Presence.Token] == 1 && Skips( s ) == 1 );
		hub.Adjacent_Existing.Except( placed ).ShouldAllBe( s => Skips( s ) == 0 );
	}

	[Fact]
	public async Task StopsWhenTheDestroyedPresenceRunOut() {
		var (_, spirit, hub) = NewGame( thresholdMet: false, destroyedPresence: 1 );

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( PlacePrompt ).ChooseFirst();
		} );

		spirit.Presence.Destroyed.Count.ShouldBe( 0 );
		hub.Adjacent_Existing.Count( s => 0 < s[spirit.Presence.Token] ).ShouldBe( 1 );
	}

	[Fact]
	public async Task WithoutTheThreshold_NoCardIsReclaimedOrRegained() {
		var (_, spirit, _) = NewGame( thresholdMet: false, destroyedPresence: 0 );
		PowerCard inDiscard = spirit.Hand.First();
		spirit.Hand.Remove( inDiscard );
		spirit.DiscardPile.Add( inDiscard );

		await When_Playing( spirit, user => user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst() );

		spirit.DiscardPile.ShouldContain( inDiscard );
	}

	#endregion Defend and place Destroyed Presence

	#region With the threshold: reclaim, or regain a forgotten unique, and maybe play it

	[Fact]
	public async Task WithTheThreshold_TheCardCanBeReclaimedFromTheDiscardPile_AndPlayedByPayingItsCost() {
		var (_, spirit, _) = NewGame( thresholdMet: true, destroyedPresence: 0 );
		PowerCard card = CostlyCard( spirit );
		spirit.Hand.Remove( card );
		spirit.DiscardPile.Add( card );
		int energy = spirit.Energy;

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.NextDecision.HasPrompt( "Select card to reclaim." ).ChooseFirst();
			user.NextDecision.HasPrompt( $"Pay {card.Cost} to play {card.Title}?" ).Choose( $"Yes, pay {card.Cost} now." );
		} );

		spirit.InPlay.ShouldContain( card );
		spirit.DiscardPile.ShouldNotContain( card );
		spirit.Energy.ShouldBe( energy - card.Cost );
	}

	[Fact]
	public async Task TheReclaimedCard_MayStayInHand_WhenThePlayerDeclinesToPay() {
		var (_, spirit, _) = NewGame( thresholdMet: true, destroyedPresence: 0 );
		PowerCard card = CostlyCard( spirit );
		spirit.Hand.Remove( card );
		spirit.DiscardPile.Add( card );
		int energy = spirit.Energy;

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.NextDecision.HasPrompt( "Select card to reclaim." ).ChooseFirst();
			user.NextDecision.HasPrompt( $"Pay {card.Cost} to play {card.Title}?" ).Choose( "No thank you." );
		} );

		spirit.Hand.ShouldContain( card );
		spirit.InPlay.ShouldNotContain( card );
		spirit.Energy.ShouldBe( energy );
	}

	[Fact]
	public async Task WithTheThreshold_AForgottenUniqueCanBeRegained() {
		var (_, spirit, _) = NewGame( thresholdMet: true, destroyedPresence: 0 );
		PowerCard forgotten = CostlyCard( spirit );
		spirit.Forget.ThisCard( forgotten );
		spirit.Hand.ShouldNotContain( forgotten );

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			// nothing to reclaim: only the regain option is possible
			user.NextDecision.HasPrompt( "Regain Unique" ).Choose( forgotten.Title );
			user.NextDecision.HasPrompt( $"Pay {forgotten.Cost} to play {forgotten.Title}?" ).Choose( "No thank you." );
		} );

		spirit.Hand.Select( c => c.Title ).ShouldContain( forgotten.Title ); // a new copy of the card: compare by title
	}

	[Fact]
	public async Task ARegainedUnique_CanBePlayedByPayingItsCost() {
		var (_, spirit, _) = NewGame( thresholdMet: true, destroyedPresence: 0 );
		PowerCard forgotten = CostlyCard( spirit );
		spirit.Forget.ThisCard( forgotten );
		int energy = spirit.Energy;

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.NextDecision.HasPrompt( "Regain Unique" ).Choose( forgotten.Title );
			user.NextDecision.HasPrompt( $"Pay {forgotten.Cost} to play {forgotten.Title}?" ).Choose( $"Yes, pay {forgotten.Cost} now." );
		} );

		spirit.InPlay.Select( c => c.Title ).ShouldContain( forgotten.Title );
		spirit.Energy.ShouldBe( energy - forgotten.Cost );
	}

	[Fact]
	public async Task ACardTheSpiritCannotAfford_IsNotOfferedToPlay() {
		var (_, spirit, _) = NewGame( thresholdMet: true, destroyedPresence: 0 );
		PowerCard forgotten = CostlyCard( spirit );
		spirit.Forget.ThisCard( forgotten );
		spirit.Energy = forgotten.Cost - 1;

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.NextDecision.HasPrompt( "Regain Unique" ).Choose( forgotten.Title );
		} );

		spirit.Hand.Select( c => c.Title ).ShouldContain( forgotten.Title ); // a new copy of the card: compare by title
	}

	[Fact]
	public async Task WhenBothAreAvailable_TheTargetChoosesBetweenReclaimingAndRegaining() {
		var (_, spirit, _) = NewGame( thresholdMet: true, destroyedPresence: 0 );
		PowerCard forgotten = spirit.Hand.First();
		spirit.Forget.ThisCard( forgotten );
		PowerCard discarded = CostlyCard( spirit );
		spirit.Hand.Remove( discarded );
		spirit.DiscardPile.Add( discarded );

		await When_Playing( spirit, user => {
			user.NextDecision.HasPrompt( HubPrompt ).ChooseFirst();
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			user.NextDecision.HasPrompt( "Select action" ).HasOptions( "Reclaim(1),Re-gain a Unique Power they previously forgot" ).Choose( "Re-gain a Unique Power they previously forgot" );
			user.NextDecision.HasPrompt( "Regain Unique" ).Choose( forgotten.Title );
			user.NextDecision.HasPrompt( $"Pay {forgotten.Cost} to play {forgotten.Title}?" ).Choose( "No thank you." );
		} );

		spirit.Hand.Select( c => c.Title ).ShouldContain( forgotten.Title );
		spirit.DiscardPile.ShouldContain( discarded ); // not reclaimed
	}

	#endregion With the threshold: reclaim, or regain a forgotten unique, and maybe play it


}
