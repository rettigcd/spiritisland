using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Spirits;

/// <summary>
/// Consider a Harmonious Nature (Sun innate, Fast, yourself), tiers 3 and 4. Tier 3: "Choose another Spirit. They Add 1
/// DestroyedPresence to one of your lands." Tier 4: "Give up to 3 of your Energy to the chosen Spirit." The playing spirit
/// chooses the spirit; the chosen spirit places its own Destroyed Presence.
/// </summary>
public class ConsiderAHarmoniousNature_Tests {

	const string ChoosePrompt = "Choose spirit to Add Destroyed Presence to one of your lands.";
	const string PlacePrompt = "Place 1 Destroyed Presence";

	/// <summary> The playing spirit has presence on a land; the other spirit has 1 Destroyed Presence. </summary>
	static (Spirit self, Spirit other, Space selfLand) NewTwoSpiritGame() {
		var (gs, self, other) = TwoSpiritGame.New( null, new RiverSurges() );
		foreach( Space s in self.Presence.Lands.ToArray() )
			s.Init( self.Presence.Token, 0 );
		Space selfLand = gs.Island.Boards[0][5].ScopeSpace;
		selfLand.Init( self.Presence.Token, 1 );
		other.Presence.Destroyed.Count = 1;
		self.Energy = 5;
		other.Energy = 0;
		return (self, other, selfLand);
	}

	const string GivePrompt = "Give Test Spirit Energy:";

	[Fact]
	public async Task Tier3_TheChosenSpiritAddsItsDestroyedPresence_ToOneOfThePlayersLands() {
		var (self, other, selfLand) = NewTwoSpiritGame();

		await TwoSpiritGame.Play( self, () => ConsiderAHarmoniousNature.Option3( self ), user => {
			user.NextDecision.HasPrompt( ChoosePrompt ).Choose( other.SpiritName );
			new VirtualUser( other ).NextDecision.HasPrompt( PlacePrompt ).Choose( $"Destroyed Presence => {selfLand.SpaceSpec.Label}" ); // the chosen spirit answers
		} );

		selfLand[other.Presence.Token].ShouldBe( 1 );
		other.Presence.Destroyed.Count.ShouldBe( 0 );
	}

	[Fact]
	public async Task Tier4_TheChosenSpiritPlaces_AndThePlayerGivesUpTo3Energy() {
		var (self, other, selfLand) = NewTwoSpiritGame();

		await TwoSpiritGame.Play( self, () => ConsiderAHarmoniousNature.Option4( self ), user => {
			user.NextDecision.HasPrompt( ChoosePrompt ).Choose( other.SpiritName );
			new VirtualUser( other ).NextDecision.HasPrompt( PlacePrompt ).Choose( $"Destroyed Presence => {selfLand.SpaceSpec.Label}" );
			user.NextDecision.HasPrompt( GivePrompt ).HasOptions( "3,2,1" ).Choose( "2" );
		} );

		self.Energy.ShouldBe( 3 );
		other.Energy.ShouldBe( 2 );
		selfLand[other.Presence.Token].ShouldBe( 1 );
	}

	[Fact]
	public async Task Tier3_ThePlayerMayChooseNobody() {
		var (self, other, selfLand) = NewTwoSpiritGame();

		await TwoSpiritGame.Play( self, () => ConsiderAHarmoniousNature.Option3( self ),
			user => user.NextDecision.HasPrompt( ChoosePrompt ).Choose( "Done" ) );

		selfLand[other.Presence.Token].ShouldBe( 0 );
		other.Presence.Destroyed.Count.ShouldBe( 1 );
	}

}
