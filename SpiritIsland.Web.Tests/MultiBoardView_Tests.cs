using SpiritIsland.Web.Oracle;
using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Tests;

/// <summary>
/// Step 9 of docs/web-multi-player/plan.md: what the client is sent for an island of several boards (the layouts <see cref="GameBuilder"/> chooses
/// for 2, 3 and 4 boards): every land has its own place, nothing is outside the world's bounds, and lands of different boards touch where the boards meet.
/// </summary>
public class MultiBoardView_Tests {

	static readonly string[] Spirits = [Basegame.RiverSurges.Name, Basegame.VitalStrength.Name, Basegame.Shadows.Name, Basegame.LightningsSwiftStrike.Name];

	static (GameState Game, StaticView View) Build( int boards ) {
		GameConfiguration cfg = new GameConfiguration { ShuffleNumber = 1 }
			.ConfigSpirits( Spirits[..boards] )
			.ConfigBoards( Lobby_BoardsBySeat[..boards] );
		GameState game = GameSetup.Builder.BuildGame( cfg );
		return (game, StaticViewBuilder.Build( game ));
	}

	static readonly string[] Lobby_BoardsBySeat = ["A", "B", "C", "D"];

	[Theory]
	[InlineData( 2 )]
	[InlineData( 3 )]
	[InlineData( 4 )]
	public void EveryLand_HasItsOwnOutline_InsideTheWorld( int boards ) {
		(GameState game, StaticView view) = Build( boards );

		view.Setup.Boards.ShouldBe( Lobby_BoardsBySeat[..boards] );
		view.Spaces.Select( s => s.Id ).ShouldBeUnique();
		view.Spaces.Length.ShouldBe( game.Spaces_Unfiltered.Count() );
		view.Spaces.ShouldAllBe( s => s.Corners.Length >= 3 );

		BoundsView world = view.WorldBounds;
		foreach( SpaceGeometry space in view.Spaces )
			foreach( PointView corner in space.Corners ) {
				corner.X.ShouldBeInRange( world.X - 0.01, world.X + world.Width + 0.01, space.Id );
				corner.Y.ShouldBeInRange( world.Y - 0.01, world.Y + world.Height + 0.01, space.Id );
			}
	}

	[Theory]
	[InlineData( 2 )]
	[InlineData( 3 )]
	[InlineData( 4 )]
	public void TheBoards_AreNextToEachOther_NotOnTopOfEachOther( int boards ) {
		(_, StaticView view) = Build( boards );

		// each board's lands are a group: the groups' centres are apart, and the lands of a group are near each other
		var centres = Lobby_BoardsBySeat[..boards].Select( name => {
			PointView[] corners = [.. view.Spaces.Where( s => s.Id.StartsWith( name ) && !s.Id.EndsWith( "0" ) ).SelectMany( s => s.Corners )];
			return (Name: name, X: corners.Average( c => c.X ), Y: corners.Average( c => c.Y ));
		} ).ToArray();
		for( int a = 0; a < centres.Length; ++a )
			for( int b = a + 1; b < centres.Length; ++b ) {
				double distance = Math.Sqrt( Math.Pow( centres[a].X - centres[b].X, 2 ) + Math.Pow( centres[a].Y - centres[b].Y, 2 ) );
				distance.ShouldBeGreaterThan( 0.3 * view.WorldBounds.Width / boards, $"boards {centres[a].Name} and {centres[b].Name} overlap" );
			}
	}

	[Theory]
	[InlineData( 2 )]
	[InlineData( 3 )]
	[InlineData( 4 )]
	public void LandsOfDifferentBoards_TouchWhereTheBoardsMeet( int boards ) {
		(_, StaticView view) = Build( boards );

		string BoardOf( string id ) => id[..1];
		int crossBoard = view.Spaces.Sum( s => s.Adjacent.Count( a => BoardOf( a ) != BoardOf( s.Id ) ) );

		crossBoard.ShouldBeGreaterThan( 0, "the boards are not joined" );
		// adjacency goes both ways
		foreach( SpaceGeometry space in view.Spaces )
			foreach( string other in space.Adjacent )
				view.Spaces.Single( s => s.Id == other ).Adjacent.ShouldContain( space.Id );
	}

	[Theory]
	[InlineData( "G", "H" )]
	[InlineData( "C", "G" )]
	[InlineData( "H", "D" )]
	public void AnyTwoBoards_IncludingTheHorizonsOnes_HaveTheirOwnLands( string first, string second ) {
		GameConfiguration cfg = new GameConfiguration { ShuffleNumber = 1 }.ConfigSpirits( Spirits[..2] ).ConfigBoards( first, second );
		StaticView view = StaticViewBuilder.Build( GameSetup.Builder.BuildGame( cfg ) );

		view.Setup.Boards.ShouldBe( [first, second] );
		view.Spaces.Select( s => s.Id ).ShouldBeUnique();
		view.Spaces.Count( s => s.Id.StartsWith( first ) ).ShouldBeGreaterThan( 5 );
		view.Spaces.Count( s => s.Id.StartsWith( second ) ).ShouldBeGreaterThan( 5 );
		view.Spaces.Sum( s => s.Adjacent.Count( a => a[..1] != s.Id[..1] ) ).ShouldBeGreaterThan( 0 ); // the two boards are joined
	}

	[Fact]
	public void TheViewOfTheGame_ForEachSpirit_ListsEveryLandOfEveryBoard() {
		GameConfiguration cfg = new GameConfiguration { ShuffleNumber = 1 }.ConfigSpirits( Spirits[..3] ).ConfigBoards( "A", "B", "C" );
		GameState game = GameSetup.Builder.BuildGame( cfg );

		GameView first = GameViewBuilder.Build( game, game.Spirits[0], hideOthersCards: true );
		GameView third = GameViewBuilder.Build( game, game.Spirits[2], hideOthersCards: true );

		first.Spaces.Select( s => s.Id ).ShouldBe( third.Spaces.Select( s => s.Id ) ); // the island is the same for everybody
		first.Spirits.Length.ShouldBe( 3 );
		first.ViewerSpiritId.ShouldBe( Spirits[0] );
		third.ViewerSpiritId.ShouldBe( Spirits[2] );
	}
}
