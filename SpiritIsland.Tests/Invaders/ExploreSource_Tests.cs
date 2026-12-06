namespace SpiritIsland.Tests.Invaders;

/// <summary> The Explore log says where each Explorer came from, so a player (and a screen drawing it) can show the Explorer coming from there. </summary>
public class ExploreSource_Tests {

	static readonly Terrain[] Terrains = [Terrain.Mountain, Terrain.Jungle, Terrain.Wetland, Terrain.Sands];

	/// <summary> Explores every terrain on Board A in turn (a new game each time, so each starts as the last did) and gives what was logged. </summary>
	static async Task<List<Log.SpaceExplored>> ExploreEveryTerrain( Action<GameState>? setUp = null ) {
		List<Log.SpaceExplored> explored = [];
		foreach( Terrain terrain in Terrains ) {
			var gs = new SoloGameState( new RiverSurges(), Boards.A );
			setUp?.Invoke( gs );
			gs.NewLogEntry += e => { if( e is Log.SpaceExplored one ) explored.Add( one ); };
			await InvaderCard.Stage1( terrain ).When_Exploring();
		}
		return explored;
	}

	[Fact]
	public async Task OnTheCoast_WithNoTownsOrCities_ExplorersComeFromTheOcean() {
		List<Log.SpaceExplored> explored = await ExploreEveryTerrain();

		explored.ShouldNotBeEmpty();
		explored.ShouldAllBe( e => e.Source != null && e.Source.IsOcean );
		explored.Select( e => e.Msg( Log.LogLevel.Info ) ).ShouldAllBe( text => System.Text.RegularExpressions.Regex.IsMatch( text, "^[A-Z][0-9]+: Explorer [(]from [A-Z][0-9]+[)]$" ) );
		explored.Select( e => e.Source!.Label ).Distinct().ShouldBe( ["A0"] );
	}

	[Fact]
	public async Task AwayFromTheCoast_ExplorersComeFromTheNeighbouringTownOrCity() {
		SpaceSpec town = Boards.A[5];
		List<Log.SpaceExplored> explored = await ExploreEveryTerrain( gs => town.ScopeSpace.Adjust( StdTokens.Town, 1 ) );

		// (an inland land next to the town has no ocean to explore from: only the town)
		Log.SpaceExplored[] fromTheTown = [.. explored.Where( e => e.Source == town )];
		fromTheTown.ShouldNotBeEmpty();
		fromTheTown.ShouldAllBe( e => e.Msg( Log.LogLevel.Info ) == $"{e.Space.Label}: Explorer (from {town.Label})" );
		fromTheTown.Any( e => e.Space != town ).ShouldBeTrue();
		explored.ShouldAllBe( e => e.Source == town || e.Source!.IsOcean );
	}
}
