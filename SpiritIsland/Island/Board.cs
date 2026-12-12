#nullable enable
namespace SpiritIsland;

public class Board {

	/// <summary>Non-stasis spaces that are 'InPlay' for current Terrain/Power.</summary>
	public IEnumerable<SpaceSpec> Spaces => Spaces_Existing.Where( x=>TerrainMapper.Current.IsInPlay(x.ScopeSpace) );

	/// <summary>Non-stasis spaces </summary>
	public IEnumerable<SpaceSpec> Spaces_Existing => _spaces.Where( SpaceSpec.Exists );

	/// <summary>All spaces, including the ones that are not in play and are in Stasis.</summary>
	public IEnumerable<SpaceSpec> Spaces_Unfiltered => _spaces;

	public int InvaderActionCount { get; set; } = 1;

	/// <summary> The space holding this board's Ocean. May be a MultiSpaceSpec when Weave Together the Fabric of Place joined the Ocean to a land. </summary>
	public SpaceSpec Ocean => Spaces_Existing.First( s => s.IsOcean && OceanParts( s ).Any( p => p.Boards.Contains( this ) ) );

	static IEnumerable<SingleSpaceSpec> OceanParts( SpaceSpec s ) => s switch {
		SingleSpaceSpec one => [one],
		MultiSpaceSpec many => many.OrigSpaces.Where( p => p.IsOcean ),
		_ => []
	};
	
	public SpaceSpec this[int index]{ get => _spaces[index]; }

	public BoardSide[] Sides => [.. _sides];

	public BoardOrientation Orientation { get; }

	public BoardLayout Layout => _layout ??= GetTransformedLayout();

	BoardLayout GetTransformedLayout() {
		var layout = BoardLayout.Get(Name)!;
		layout.ReMap(Orientation.GetTransformMatrix());
		return layout;
	}

	#region constructor

	public Board(
		string name,
		BoardOrientation orientation,
		params SSS[] spaces
	) {
		Name = name;
		Orientation = orientation;
		if( spaces.Length == 0 )
			throw new Exception("Each Board should have 9 spaces but this one has 0.");

		// attach spaces
		_spaces = spaces
			.Select(s => new SingleSpaceSpec(s.terrain, s.label, this, s.startingItems))
			.ToArray();
		_originalOrder = _spaces.Select( s => s.Label ).ToArray();
	}

	#endregion

	public string Name { get; }

	/// <summary>
	/// public so we can build a test board.
	/// </summary>
	public void SetNeighbors(int srcIndex, params int[] neighborIndex){
		_spaces[srcIndex].SetAdjacentToSpaces( neighborIndex.Select(i=>_spaces[i] ).ToArray());
	}

	/// <summary> Used by Weave Together... </summary>
	/// <remarks>
	/// A land put back (Unweave) goes back where it was, not to the end: the order of the board's lands is the order the
	/// Invaders act in, and a restored game, whose board is built in the original order, has to act in the same order as the
	/// live one did (found by the self-play runner: a Ravage after an unweave cascaded Blight from a different land first).
	/// It also keeps board[i] meaning the same land. Lands not on the original board (a woven land) go after them.
	/// </remarks>
	public void AddSpace(SpaceSpec space) {
		_spaces = [.. _spaces.Union( [space] ).OrderBy( s => Array.IndexOf( _originalOrder, s.Label ) is int i and >= 0 ? i : int.MaxValue )];
	}

	/// <returns> Used by Weave Together... </returns>
	public SpaceSpec[] Remove(SpaceSpec space) {
		// The board's own instance: spaces are equal by label, and a caller may pass an equal but new one (Unweave rebuilds the
		// woven land), whose empty adjacency would leave the neighbors still linked to it (found by the self-play runner).
		space = _spaces.FirstOrDefault( s => s == space ) ?? space;
		var oldAdj = space.Adjacent_Existing.ToArray();
		space.Disconnect();
		_spaces = _spaces.Where(s => s != space).ToArray();
		return oldAdj;
	}

	public BoardSide DefineSide( params int[] spaceIndexes ) {
		var side = new BoardSide( this, spaceIndexes.Select( i => _spaces[i] ).ToArray() );
		_sides.Add( side );
		return side;
	}

	BoardLayout? _layout;
	readonly List<BoardSide> _sides = [];
	SpaceSpec[] _spaces;
	readonly string[] _originalOrder;



}

#nullable disable