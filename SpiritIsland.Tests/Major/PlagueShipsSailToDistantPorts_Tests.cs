namespace SpiritIsland.Tests.Major;

/// <summary>
/// Solo-game behaviour of Plague Ships Sail to Distant Ports.
/// The threshold (2 fire, 2 water, 2 animal) lets the spirits jointly spend 3 Energy per player (Disease
/// removed aids it, 3 Energy each) to remove the top Fear card, instead of adding 4 Disease.
/// </summary>
public class PlagueShipsSailToDistantPorts_Tests {

	const string Threshold = "2 fire,2 water,2 animal";
	const string ThresholdPrompt = "Activate Element Threshold?";
	const string SelectAction = "Select action";
	const string AddDiseaseOption = "Add Disease";
	const string PayOption = "Spend 3 Energy/Player (aided by Disease) to remove Fear Card";
	static string PayPrompt( int stillNeeded ) => $"Pay {stillNeeded} to remove Fear Card (1/Spirit 3/Disease)";

	/// <summary> A solo game: a coastal target land and optionally the threshold met. (The Fear deck already has cards to remove.) </summary>
	static (SoloGameState gs, Spirit spirit, SpaceSpec target, SpaceSpec other) NewGame( int energy, bool thresholdMet = true ) {
		var gs = new SoloGameState();
		Spirit spirit = gs.Spirit;
		spirit.Energy = energy;
		if( thresholdMet )
			foreach( var (el, count) in ElementStrings.Parse( Threshold ) )
				spirit.Elements[el] = count;
		SpaceSpec target = gs.Board.Spaces.First( s => s.IsCoastal );
		SpaceSpec other = gs.Board.Spaces.Last( s => s != target );
		return (gs, spirit, target, other);
	}

	static Task When_Playing( Spirit spirit, SpaceSpec target, Action<VirtualUser> userActions )
		=> PlayAsync( spirit, target ).AwaitUser( userActions ).ShouldComplete( "Plague Ships" );

	static async Task PlayAsync( Spirit spirit, SpaceSpec target ) {
		await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
		await PlagueShipsSailToDistantPorts.ActAsync( spirit.Target( target ) );
	}

	static int DiseaseOnIsland( SoloGameState gs ) => gs.Board.Spaces.Sum( s => gs.Tokens[s].Disease.Count );

	#region Without the threshold: add Disease

	[Fact]
	public async Task WithoutTheThreshold_4DiseaseAreAdded_AndNoOneIsAskedToPay() {
		var (gs, spirit, target, _) = NewGame( energy: 5, thresholdMet: false );
		int fearCards = gs.Fear.Deck.Count;

		await When_Playing( spirit, target, user => {
			for( int i = 1; i <= 4; ++i )
				user.NextDecision.HasPrompt( $"Add Disease ({i} of 4)" ).ChooseFirst();
		} );

		DiseaseOnIsland( gs ).ShouldBe( 4 );
		gs.Tokens[target].Disease.Count.ShouldBe( 0 ); // not in the target land
		spirit.Energy.ShouldBe( 5 );
		gs.Fear.Deck.Count.ShouldBe( fearCards ); // no Fear card was removed
	}

	#endregion Without the threshold: add Disease

	#region With the threshold: can the spirits afford to pay?

	[Fact]
	public async Task WhenTheEnergyCoversTheCost_BothActionsAreOffered() {
		var (_, spirit, target, _) = NewGame( energy: 5 );

		await When_Playing( spirit, target, user => {
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( SelectAction ).HasOptions( $"{AddDiseaseOption},{PayOption}" ).Choose( AddDiseaseOption );
			for( int i = 1; i <= 4; ++i )
				user.NextDecision.ChooseFirst();
		} );
	}

	[Fact]
	public async Task WhenTheSpiritsCannotAffordIt_OnlyAddDiseaseIsOffered() {
		var (_, spirit, target, _) = NewGame( energy: 2 ); // the cost is 3 and there is no Disease to remove

		await When_Playing( spirit, target, user => {
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			// nothing to choose between: straight to adding Disease
			for( int i = 1; i <= 4; ++i )
				user.NextDecision.HasPrompt( $"Add Disease ({i} of 4)" ).ChooseFirst();
		} );
	}

	[Fact]
	public async Task DiseaseCountsTowardsWhatTheSpiritsCanAfford() {
		var (gs, spirit, target, other) = NewGame( energy: 0 );
		gs.Tokens[other].Init( Token.Disease, 1 ); // worth 3: covers the whole cost

		await When_Playing( spirit, target, user => {
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( SelectAction ).HasOptions( $"{AddDiseaseOption},{PayOption}" ).Choose( AddDiseaseOption );
			for( int i = 1; i <= 4; ++i )
				user.NextDecision.ChooseFirst();
		} );
	}

	#endregion With the threshold: can the spirits afford to pay?

	#region Paying to remove the Fear card

	[Fact]
	public async Task PayingWithEnergy_TakesOneEnergyPerPick_DoesThe3Damage_AndRemovesTheTopFearCard() {
		var (gs, spirit, target, _) = NewGame( energy: 3 );
		gs.Tokens[target].Given_HasTokens( "1E@1" ); // 3 damage kills it
		int fearCards = gs.Fear.Deck.Count;

		await When_Playing( spirit, target, user => {
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( SelectAction ).Choose( PayOption );
			user.NextDecision.HasPrompt( "Damage (3 remaining)" ).ChooseFirst(); // the Explorer
			for( int stillNeeded = 3; 0 < stillNeeded; --stillNeeded )
				user.NextDecision.HasPrompt( PayPrompt( stillNeeded ) ).Choose( spirit.SpiritName );
		} );

		spirit.Energy.ShouldBe( 0 );
		gs.Fear.Deck.Count.ShouldBe( fearCards - 1 );
		gs.Tokens[target].InvaderTotal().ShouldBe( 0 );
	}

	[Fact]
	public async Task PayingWithDisease_EachDiseaseIsWorth3_AndIsRemoved() {
		var (gs, spirit, target, other) = NewGame( energy: 0 );
		gs.Tokens[other].Init( Token.Disease, 1 );
		int fearCards = gs.Fear.Deck.Count;

		await When_Playing( spirit, target, user => {
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( SelectAction ).Choose( PayOption );
			user.NextDecision.HasPrompt( PayPrompt( 3 ) ).ChooseFirst(); // the Disease (the only option besides Done)
		} );

		gs.Tokens[other].Disease.Count.ShouldBe( 0 );
		gs.Fear.Deck.Count.ShouldBe( fearCards - 1 );
	}

	[Fact]
	public async Task WhenADiseaseCoversMoreThanIsLeftToPay_TheFearCardIsStillRemoved() {
		// (1 Energy and 1 Disease: 3 needed, 1 + 3 paid. The cost went below 0 and the card was only removed at exactly 0.)
		var (gs, spirit, target, other) = NewGame( energy: 1 );
		gs.Tokens[other].Init( Token.Disease, 1 );
		int fearCards = gs.Fear.Deck.Count;

		await When_Playing( spirit, target, user => {
			user.NextDecision.HasPrompt( ThresholdPrompt ).Choose( "Yes" );
			user.NextDecision.HasPrompt( SelectAction ).Choose( PayOption );
			user.NextDecision.HasPrompt( PayPrompt( 3 ) ).Choose( spirit.SpiritName ); // 2 still needed
			user.NextDecision.HasPrompt( PayPrompt( 2 ) ).ChooseFirst(); // the Disease
		} );

		spirit.Energy.ShouldBe( 0 );
		gs.Tokens[other].Disease.Count.ShouldBe( 0 );
		gs.Fear.Deck.Count.ShouldBe( fearCards - 1 );
	}

	#endregion Paying to remove the Fear card



}
