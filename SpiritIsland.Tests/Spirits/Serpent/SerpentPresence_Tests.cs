using SpiritIsland.FeatherAndFlame;

namespace SpiritIsland.Tests.Spirits.SerpentNS;

/// <summary>
/// Serpent's Earth slot is shared by both tracks: the real one is on the Energy track, the Card-play track has a stand-in.
/// Found by the self-play runner: the stand-in was static (every game ever made stayed alive through it: look:64 workers
/// passed 4 GB in seconds), and the Energy track's Earth slot was compared with a new Track, so it never matched.
/// </summary>
public class SerpentPresence_Tests {

	static async Task<SerpentPresence> RevealCardPlays( SerpentPresence presence, int count ) {
		while( presence.CardPlays.Revealed.Count() < count )
			await presence.CardPlays.RevealAsync( presence.CardPlays.RevealOptions.First() );
		return presence;
	}

	static async Task RevealEnergy( SerpentPresence presence, int count ) {
		while( presence.Energy.Revealed.Count() < count )
			await presence.Energy.RevealAsync( presence.Energy.RevealOptions.First() );
	}

	[Fact]
	public async Task TwoGames_DoNotShareTheCardPlayEarthSlot() {
		var a = (SerpentPresence)new SoloGameState( new SerpentSlumbering(), Boards.A ).Spirit.Presence;
		var b = (SerpentPresence)new SoloGameState( new SerpentSlumbering(), Boards.B ).Spirit.Presence;
		await RevealCardPlays( a, 4 );
		await RevealCardPlays( b, 4 );
		// (the next card-play slot is the Earth stand-in)
		a.CardPlays.RevealOptions.First().ShouldNotBeSameAs( b.CardPlays.RevealOptions.First() );
	}

	[Fact]
	public async Task RevealingTheEarthEnergySlot_RevealsTheCardPlayEarthSlot() {
		var gs = new SoloGameState( new SerpentSlumbering(), Boards.A );
		var presence = (SerpentPresence)gs.Spirit.Presence;
		await RevealCardPlays( presence, 4 );
		await RevealEnergy( presence, 4 );

		// When: the Earth energy slot is revealed (the 5th energy slot)
		await presence.Energy.RevealAsync( presence.Energy.RevealOptions.First() );

		// Then: the card-play track's Earth slot is revealed with it
		presence.CardPlays.Revealed.Count().ShouldBe( 5 );
	}

	[Fact]
	public async Task TheEarthEnergySlot_IsOfferedOnlyOnceFourCardPlaySlotsAreRevealed() {
		var gs = new SoloGameState( new SerpentSlumbering(), Boards.A );
		var presence = (SerpentPresence)gs.Spirit.Presence;
		await RevealEnergy( presence, 4 ); // next on the Energy track: Earth
		await RevealCardPlays( presence, 2 );

		presence.RevealOptions().Select( o => o.Text ).ShouldNotContain( t => t.Contains( "earth" ) );

		await RevealCardPlays( presence, 4 );
		presence.RevealOptions().Select( o => o.Text ).ShouldContain( t => t.Contains( "earth" ) );
	}
}
