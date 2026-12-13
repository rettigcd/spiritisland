namespace SpiritIsland;

public sealed class Island : IHaveMemento {

	#region constructor
	public Island(params Board[] boards) {
		Boards = boards; // assigning before validation to simplify validation code

		ValidateNoOverlap();
		ValidateAccessibleOceans();

		ConnectSides();
	}

	void ValidateAccessibleOceans() {
		if(HidesAnOcean(Boards.Select(b=>b.Orientation)))
			throw new ArgumentException( $"Invalid layout. Ocean is hidden." );
	}

	static bool HidesAnOcean(IEnumerable<BoardOrientation> boards) {
		HashSet<SideCoords> sides = [];
		foreach(var board in boards)
			for(int i = 0; i < 3; ++i)
				sides.Add( board.SideCoord( i ) );
		return boards.Any( b => sides.Contains( b.OceanSideReversed ) );
	}

	void ValidateNoOverlap() {
		if(HasOverlap(Boards.Select(b=>b.Orientation)))
			throw new Exception( "Boards overlap" );
	}

	static bool HasOverlap(IEnumerable<BoardOrientation> boards) {
		var boardCount = boards.Count();
		return boards.Select( b => b.OddCorner ).Distinct().Count() != boardCount
			|| boards.Select( b => b.EvenCorner ).Distinct().Count() != boardCount;
	}

	void ConnectSides() {
		for(int b1 = 0; b1 < Boards.Length - 1; ++b1) {
			Board focusBoard = Boards[b1];
			var remainingBoards = Boards.Skip(b1);
			for(int s1 = 0; s1 < 3; s1++) {
				SideCoords focusSide = focusBoard.Orientation.SideCoord(s1);
				SideCoords side1Reversed = new SideCoords(focusSide.To,focusSide.From);
				foreach(Board board2 in remainingBoards) {
					for(int s2 = 0; s2<3; ++s2) {
						SideCoords side2 = board2.Orientation.SideCoord( s2 );
						if(side1Reversed == side2)
							board2.Sides[s2].ConnectTo( focusBoard.Sides[s1] );
					}
				}
			}
		}
	}

	#endregion

	public BoardOrientation[] AvailableConnections() {
		var openSides = Boards.SelectMany(board=>board.Orientation.Sides)
			.GroupBy(s=>s)
			.Where(grp=>grp.Count() == 1)
			.Select(grp=>grp.Key)
			.ToArray();

		List<BoardOrientation> orig = Boards.Select(b=>b.Orientation).ToList();

		return openSides
			.SelectMany(side => boardSideIndex.Select(i=>BoardOrientation.ToMatchSide(i,side) ))
			.Where(newOrient=> {
				BoardOrientation[] tmplistForComparing = [newOrient, ..orig];
				return !HasOverlap(tmplistForComparing) && !HidesAnOcean(tmplistForComparing);
			} )
			.ToArray();
	}

	public Board[] Boards { get; private set; }

	public void RemoveBoard( Board b ) {
		Boards = Boards.Where( x => x != b ).ToArray();
	}

	/// <summary>
	/// Makes the island's boards the ones a save has (<see cref="ToJson"/>) by taking away the boards it no longer has and adding the ones it
	/// has now, leaving the boards that stay as they are (a power may have changed their spaces' connections). False, and nothing changed, when
	/// the boards that stay are not the first boards of the save in the same places: then the island has to be built again
	/// (<see cref="FromJson"/>).
	/// </summary>
	public bool TryChangeBoardsTo( JsonArray json ) {
		JsonArray[] saved = [.. ( (JsonArray)json[0]! ).Select( n => (JsonArray)n! )];
		string[] names = [.. saved.Select( b => b[0]!.GetValue<string>() )];
		Board[] stay = [.. Boards.Where( b => names.Contains( b.Name ) )];
		for( int i = 0; i < stay.Length; ++i ) {
			BoardOrientation o = stay[i].Orientation;
			if( names[i] != stay[i].Name
				|| saved[i][1]!.GetValue<int>() != o.Offset.X || saved[i][2]!.GetValue<int>() != o.Offset.D60 || saved[i][3]!.GetValue<int>() != o.RotationSteps )
				return false;
		}

		foreach( Board gone in Boards.Except( stay ).ToArray() ) {
			foreach( SpaceSpec space in gone.Spaces_Unfiltered )
				space.Disconnect(); // (the other boards' lands are no longer next to it)
			RemoveBoard( gone );
		}
		for( int i = stay.Length; i < saved.Length; ++i ) {
			JsonArray b = saved[i];
			Board added = BoardFactory.Build( b[0]!.GetValue<string>(), new BoardOrientation( new BoardCoord( b[1]!.GetValue<int>(), b[2]!.GetValue<int>() ), b[3]!.GetValue<int>() ) );
			added.InvaderActionCount = b[4]!.GetValue<int>();
			Boards = [.. Boards, added];
			ConnectToTheOtherBoards( added );
		}
		ValidateNoOverlap();
		ValidateAccessibleOceans();
		return true;
	}

	/// <summary> Connects the sides of a board to the sides of the other boards that they touch (as <see cref="ConnectSides"/> does for them all). </summary>
	void ConnectToTheOtherBoards( Board added ) {
		foreach( Board other in Boards.Where( b => b != added ) )
			for( int s1 = 0; s1 < 3; s1++ ) {
				SideCoords otherSide = other.Orientation.SideCoord( s1 );
				SideCoords otherReversed = new SideCoords( otherSide.To, otherSide.From );
				for( int s2 = 0; s2 < 3; ++s2 )
					if( otherReversed == added.Orientation.SideCoord( s2 ) )
						added.Sides[s2].ConnectTo( other.Sides[s1] );
			}
	}

	/// <summary>
	/// Adds a board where its orientation puts it, joined to the boards whose sides it touches there: the same joins a save and
	/// load makes (<see cref="TryChangeBoardsTo"/>), so the lands next to each other match the layout and survive a restore.
	/// </summary>
	public void AddBoard( Board added ) {
		Boards = [.. Boards, added];
		ConnectToTheOtherBoards( added );
		ValidateNoOverlap();
		ValidateAccessibleOceans();
	}

	/// <summary> Joins two given sides, whatever the boards' orientations say (a restore joins by orientation: see <see cref="AddBoard(Board)"/>). </summary>
	public void AddBoard( BoardSide newBoardSide, BoardSide existing ) {
		newBoardSide.ConnectTo( existing );
		var boardList = Boards.ToList();
		boardList.Add( newBoardSide.Board );
		Boards = [..boardList];
		ValidateNoOverlap();
		ValidateAccessibleOceans();
	}

	#region Json

	/// <summary>
	/// [ boards, terrain ] - boards: [ [name, offsetX, offsetD60, rotationSteps, invaderActionCount], ...],
	/// following BoardInfo's exact field list; terrain: [ [spaceLabel, (int)Terrain], ... ] for
	/// SingleSpaceSpec native-terrain overrides, following MyMemento's exact field list. No
	/// ISerializationContext needed - unlike Tokens_ForIsland, nothing here references a Spirit or
	/// another ISpaceEntity; boards/terrain are fully self-contained.
	/// </summary>
	public JsonArray ToJson() {
		var boards = new JsonArray( Boards
			.Select( b => (JsonNode)new JsonArray( b.Name, b.Orientation.Offset.X, b.Orientation.Offset.D60, b.Orientation.RotationSteps, b.InvaderActionCount ) )
			.ToArray() );

		var terrain = new JsonArray( Boards.SelectMany( b => b.Spaces_Unfiltered ).OfType<SingleSpaceSpec>()
			.Select( s => (JsonNode)new JsonArray( s.Label, (int)s.NativeTerrain ) )
			.ToArray() );

		// Lands woven into one (Weave Together the Fabric of Place, until time passes): [ [original labels], [adjacent labels] ].
		var woven = new JsonArray( Boards.SelectMany( b => b.Spaces_Unfiltered ).OfType<MultiSpaceSpec>().Distinct()
			.Select( m => (JsonNode)new JsonArray(
				new JsonArray( m.OrigSpaces.Select( s => (JsonNode)s.Label ).ToArray() ),
				new JsonArray( m.Adjacent_Existing.Select( s => (JsonNode)s.Label ).ToArray() ) ) )
			.ToArray() );

		return new JsonArray( boards, terrain, woven );
	}

	/// <summary>
	/// Weaves the lands that were woven when saved (<see cref="ToJson"/>'s third part) into one again, on an island whose lands are
	/// not woven (a freshly built game). Without this a game saved while lands were woven could not be loaded (found by the
	/// self-play runner). Joins already in place are left alone.
	/// </summary>
	public void RestoreWovenFromJson( JsonArray woven ) {
		var byLabel = Boards.SelectMany( b => b.Spaces_Unfiltered ).Distinct().ToDictionary( s => s.Label );
		var joined = new List<(MultiSpaceSpec Multi, JsonArray Adjacent)>();
		foreach( JsonNode? node in woven ) {
			var entry = (JsonArray)node!;
			string[] parts = [.. ( (JsonArray)entry[0]! ).Select( n => n!.GetValue<string>() )];
			if( byLabel.ContainsKey( string.Join( ":", parts.Order() ) ) ) continue;
			SpaceSpec[] origs = [.. parts.Select( l => byLabel[l] )];
			var multi = MultiSpaceSpec.Build( origs );
			foreach( SpaceSpec orig in origs ) { orig.RemoveFromBoard(); byLabel.Remove( orig.Label ); }
			foreach( Board board in multi.Boards ) board.AddSpace( multi );
			byLabel[multi.Label] = multi;
			joined.Add( (multi, (JsonArray)entry[1]!) );
		}
		foreach( var (multi, adjacent) in joined ) // after all joins: a woven land may border another
			multi.SetAdjacentToSpaces( [.. adjacent.Select( n => byLabel[n!.GetValue<string>()] )] );
	}

	/// <remarks>
	/// Goes through the normal constructor so cross-board connections get re-established - the same
	/// path initial game setup already uses (GameState's ctor: `Island = new Island(boards)`).
	/// MyMemento.Restore used to assign src.Boards directly, skipping ConnectSides() - a real bug (fixed
	/// alongside this), not a deliberate shortcut - so both paths now behave the same way.
	/// </remarks>
	public static Island FromJson( JsonArray json ) {
		Board[] boards = ((JsonArray)json[0]!).Select( node => {
			var b = (JsonArray)node!;
			var orientation = new BoardOrientation( new BoardCoord( b[1]!.GetValue<int>(), b[2]!.GetValue<int>() ), b[3]!.GetValue<int>() );
			Board board = BoardFactory.Build( b[0]!.GetValue<string>(), orientation );
			board.InvaderActionCount = b[4]!.GetValue<int>();
			return board;
		} ).ToArray();

		var island = new Island( boards );
		island.RestoreTerrainFromJson( (JsonArray)json[1]! );
		return island;
	}

	/// <summary> Puts back the native terrain of the lands that a power changed ([ [spaceLabel, (int)Terrain], ... ], as <see cref="ToJson"/> writes it). </summary>
	public void RestoreTerrainFromJson( JsonArray terrain ) {
		var spacesByLabel = Boards.SelectMany( b => b.Spaces_Unfiltered ).OfType<SingleSpaceSpec>().ToDictionary( s => s.Label );
		foreach( JsonNode? node in terrain ) {
			var pair = (JsonArray)node!;
			spacesByLabel[pair[0]!.GetValue<string>()].NativeTerrain = (Terrain)pair[1]!.GetValue<int>();
		}
	}

	#endregion Json

	#region Memento

	object IHaveMemento.Memento {
		get => new MyMemento( this );
		set => ((MyMemento)value).Restore( this );
	}

	static readonly int[] boardSideIndex = [0,1,2];

	class MyMemento( Island _src ) {
		public void Restore( Island src ) {
			src.Boards = boards.Select( b => b.Restore() ).ToArray();
			src.ConnectSides(); // re-establish cross-board adjacency on the freshly-rebuilt Board objects - previously skipped (an oversight, not deliberate; see FromJson's remarks)
			foreach(SingleSpaceSpec space in src.Boards.SelectMany(b=>b.Spaces_Unfiltered).OfType<SingleSpaceSpec>())
				space.NativeTerrain = nativeTerrain[space.Label];
		}
		readonly BoardInfo[] boards = _src.Boards.Select( b => new BoardInfo( b ) ).ToArray();
		readonly Dictionary<string,Terrain> nativeTerrain = _src.Boards.SelectMany( b => b.Spaces_Unfiltered ).OfType<SingleSpaceSpec>()
				.ToDictionary( s => s.Label, s => s.NativeTerrain );
	}

	class BoardInfo( Board _board ) {
		readonly string _name = _board.Name;
		readonly BoardOrientation _orientation = _board.Orientation;
		readonly int _invaderActionCount = _board.InvaderActionCount;
		public Board Restore() {
			var board = BoardFactory.Build( _name, _orientation ); // supplies spaces
			board.InvaderActionCount = _invaderActionCount;
			return board;
		}
	}

	#endregion

}