#nullable enable
namespace SpiritIsland;

public interface IRestoreable {
	public void Restore();
}

public abstract class SpaceSpec(string label, Board[] boards)
	: IOption 
	, ISeeAllNeighbors<SpaceSpec>
	, IEquatable<SpaceSpec>
{

	readonly List<SpaceSpec> _adjacent = [];

	public abstract SpaceLayout Layout { get; }

	public virtual Board[] Boards => boards;

	string IOption.Text => Label;
	public string Label { get; } = label;

	public bool IsSand => Is( Terrain.Sands );

	public bool IsJungle => Is( Terrain.Jungle );

	public bool IsWetland => Is( Terrain.Wetland );

	public bool IsMountain => Is( Terrain.Mountain );	

	public bool IsOcean => Is( Terrain.Ocean );
	public bool IsDestroyed => Is( Terrain.Destroyed );

	public bool IsCoastal { get; protected set; }

	public override string ToString() => Label;

	public abstract bool Is( Terrain terrain );
	public abstract bool IsOneOf( params Terrain[] options );

	public abstract int InvaderActionCount { get; }

	public bool DoesExists { get; set; } = true; // absolute Stasis
	/// <summary> Is not in stasis.</summary>
	public static bool Exists( SpaceSpec space ) => space.DoesExists;

	#region Connectivity

	/// <summary> Existing </summary>
	public IEnumerable<SpaceSpec> Adjacent => _adjacent;

	/// <summary> Existing </summary>
	public IEnumerable<SpaceSpec> Adjacent_Existing => _adjacent.Where(Exists);

	public IEnumerable<SpaceSpec> Range( int maxDistance ) => this.CalcDistances( maxDistance ).Keys;

	#endregion

	/// <summary> If adjacent to ocean, sets is-coastal </summary>
	public void SetAdjacentToSpaces( params SpaceSpec[] spaces ) {
		foreach(var land in spaces) {
			if(land == this) continue;
			Connect( land );
			land.Connect( this );
		}
	}

	/// <summary> Used the Current ActionScope to get the tokens </summary>
	public Space ScopeSpace => ActionScope.Current.AccessTokens(this);

	//  This is not safe for UI:  	public static implicit operator Space( Space space ) => space?.Tokens;

	#region Connect / Disconnect

	void Connect( SpaceSpec adjacent ) {
		if(adjacent == this) return; // lands are not adjacent to self
		this._adjacent.Add( adjacent );
		if(adjacent.IsOcean)
			this.IsCoastal = true;
	}
	public void Disconnect() {
		// Remove us from neighbors adjacent list
		foreach(var a in _adjacent) {
			a._adjacent.Remove( this );
			// Coastal came from being next to an Ocean: a land next to an Ocean woven into a land is coastal only while
			// the weave lasts (found by the self-play runner: a restored game, built afresh, offered different targets).
			if( this.IsOcean ) a.IsCoastal = a.IsCoastalByMakeup || a._adjacent.Any( x => x.IsOcean );
		}
		// Remove neighbors from our list.
		_adjacent.Clear();
	}

	/// <summary> Coastal whatever its neighbors (a woven land that is part Ocean). </summary>
	protected virtual bool IsCoastalByMakeup => false;

	public class DisconnectSpaceResults : IRestoreable {
		public required SpaceSpec Space { get; set; }
		public required SpaceSpec[] OldAdjacents { get; set; }

		public void Restore() {
			foreach(var board in Space.Boards) board.AddSpace( Space );
			Space.SetAdjacentToSpaces( OldAdjacents );
		}
	}

	public virtual IRestoreable RemoveFromBoard() {
		return new DisconnectSpaceResults {
			OldAdjacents = Boards.SelectMany(b=>b.Remove(this)).Distinct().ToArray(),
			Space = this,
		};
	}

	#endregion

	#region override Equality
	// Overriding so that when game is rewound and board state is restored, tokens from old spaces appear on new spaces.
	public override int GetHashCode() => Label.GetHashCode();
	public override bool Equals( object? obj ) => Equals( obj as SpaceSpec );
	public bool Equals( SpaceSpec? other ) => other is not null && other.Label == Label;
	static public bool operator==(SpaceSpec left, SpaceSpec right) => Object.ReferenceEquals(left,right) || left is not null && left.Equals( right );
	static public bool operator!=(SpaceSpec left, SpaceSpec right) => !Object.ReferenceEquals( left, right ) && (left is null || !left.Equals( right ));
	#endregion

	#region Moving

	/// <summary> Triggers IModifyRemoving but does NOT publish TokenRemovedArgs. </summary>
	public Task<(ITokenRemovedArgs,Func<ITokenRemovedArgs,Task>)> SourceAsync( IToken token, int count, RemoveReason reason = RemoveReason.Removed )
		=> ScopeSpace.SourceAsync(token,count,reason);
	public Task<(ITokenAddedArgs, Func<ITokenAddedArgs,Task>)> SinkAsync( IToken token, int count, AddReason addReason = AddReason.Added ) 
		=> ScopeSpace.SinkAsync(token, count, addReason);

	#endregion

}
