using SpiritIsland.FeatherAndFlame;

namespace SpiritIsland.Tests.Spirits.SerpentNS;

/// <summary>
/// Serpent Wakes in Power (Serpent innate, Slow, yourself). Tier 2: "Add 1 presence to range-1. Other spirits with 2 or
/// more Absorbed Presence may do likewise." Tier 3: "Gain a Major Power without Forgetting. Other Spirits with 3 or more
/// Absorbed Presence may do likewise." (Tier 1: Energy for the Serpent and for the others with any Absorbed Presence.)
/// Written to the card text. Each qualifying spirit answers for itself.
/// </summary>
public class SerpentWakesInPower_Tests {

	/// <summary> The Serpent plays; the other spirit has presence on the board and has been absorbed this many times. </summary>
	static (SerpentSlumbering serpent, Spirit other, SerpentPresence presence) NewTwoSpiritGame( int absorbed ) {
		var serpent = new SerpentSlumbering();
		var (gs, _, other) = TwoSpiritGame.New( new RiverSurges(), serpent );
		var presence = (SerpentPresence)serpent.Presence;
		for( int i = 0; i < absorbed; ++i )
			presence.AbsorbedPresences.Add( other );
		serpent.Energy = 0;
		other.Energy = 0;
		return (serpent, other, presence);
	}

	const string PlacePrompt = "Select Presence to place";

	static string OtherPlace( Spirit other, string land ) => $"2 energy => {land}";

	[Fact]
	public async Task Tier2_ASpiritWith2OrMoreAbsorbedPresence_AddsAPresenceToo_AndAllWithAnyGain1Energy() {
		var (serpent, other, _) = NewTwoSpiritGame( absorbed: 2 );

		await TwoSpiritGame.Play( serpent, () => SerpentWakesInPower.Option2Async( serpent ), user => {
			user.NextDecision.HasPrompt( PlacePrompt ).Choose( "fire energy => A1" );
			new VirtualUser( other ).NextDecision.HasPrompt( PlacePrompt ).Choose( OtherPlace( other, "B1" ) ); // the other spirit places its own
		} );

		serpent.Energy.ShouldBe( 1 );
		other.Energy.ShouldBe( 1 );
		serpent.Presence.Lands.Any( s => s.SpaceSpec.Label == "A1" ).ShouldBeTrue();
		other.Presence.Lands.Any( s => s.SpaceSpec.Label == "B1" ).ShouldBeTrue();
	}

	[Fact]
	public async Task Tier2_ASpiritWithOnly1AbsorbedPresence_GainsTheEnergy_ButIsNotAskedToPlace() {
		var (serpent, other, _) = NewTwoSpiritGame( absorbed: 1 );

		await TwoSpiritGame.Play( serpent, () => SerpentWakesInPower.Option2Async( serpent ),
			user => user.NextDecision.HasPrompt( PlacePrompt ).Choose( "fire energy => A1" ) ); // only the Serpent is asked

		other.Energy.ShouldBe( 1 );
	}

	[Fact]
	public async Task Tier3_ASpiritWith3OrMoreAbsorbedPresence_AlsoGainsAMajorPower() {
		var (serpent, other, _) = NewTwoSpiritGame( absorbed: 3 );
		int serpentHand = serpent.Hand.Count;
		int otherHand = other.Hand.Count;

		await TwoSpiritGame.Play( serpent, () => SerpentWakesInPower.Option3Async( serpent ), user => {
			user.NextDecision.HasPrompt( PlacePrompt ).Choose( "fire energy => A1" );
			var otherUser = new VirtualUser( other );
			otherUser.NextDecision.HasPrompt( PlacePrompt ).Choose( OtherPlace( other, "B1" ) );
			user.SelectMajorPowerCard(); // the Serpent's Major Power, without forgetting
			otherUser.SelectMajorPowerCard();
		} );

		serpent.Hand.Count.ShouldBe( serpentHand + 1 );
		other.Hand.Count.ShouldBe( otherHand + 1 );
	}

	[Fact]
	public async Task Tier3_ASpiritWithOnly2AbsorbedPresence_PlacesButIsNotOfferedAMajorPower() {
		var (serpent, other, _) = NewTwoSpiritGame( absorbed: 2 );
		int otherHand = other.Hand.Count;

		await TwoSpiritGame.Play( serpent, () => SerpentWakesInPower.Option3Async( serpent ), user => {
			user.NextDecision.HasPrompt( PlacePrompt ).Choose( "fire energy => A1" );
			new VirtualUser( other ).NextDecision.HasPrompt( PlacePrompt ).Choose( OtherPlace( other, "B1" ) );
			user.SelectMajorPowerCard(); // only the Serpent
		} );

		other.Hand.Count.ShouldBe( otherHand );
	}

}
