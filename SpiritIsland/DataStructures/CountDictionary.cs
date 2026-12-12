#nullable enable
using System.Diagnostics.CodeAnalysis;

namespace SpiritIsland;

/// <summary>
/// Creates a dictionary of int Values that defaults to 0 when key not present.
/// Keys enumerate in the order they were (last) added. A plain Dictionary reuses the slots of removed keys, so its order
/// depended on what had been removed before, and a game restored from a save (which adds them fresh, in saved order)
/// could run a land's handlers in a different order than the game it was saved from (self-play, Stone seed 3).
/// </summary>
public class CountDictionary<K> : IDictionary<K,int> where K:notnull {

	#region constructor

	public CountDictionary(){
		_inner = [];
	}

	public CountDictionary(IEnumerable<K> items) {
		_inner = [];
		foreach( var grp in items.GroupBy( x => x ) )
			_inner.Add( grp.Key, grp.Count() );
	}


	public CountDictionary(Dictionary<K,int> inner){
		_inner = [];
		foreach( var (key, count) in inner )
			if( count != 0 )
				_inner.Add( key, count );
	}

	#endregion

	public int this[K key] {
		get { return _inner.TryGetValue( key, out int value ) ? value : 0; }
		set {
			if(value != 0)
				_inner[key] = value;
			else 
				_inner.Remove( key );
		}
	}

	public bool Contains( K key ) => _inner.ContainsKey(key);

	public bool Contains( IDictionary<K, int> subset ) {
		return subset.All( pair => pair.Value <= this[pair.Key] );
	}


	/// <summary>
	/// Set-like operation.  Returns a new CountDictionary containing current items less other items
	/// </summary>
	public CountDictionary<K> Except( IDictionary<K, int> other ) {
		var result = new CountDictionary<K>();
		foreach(var key in this.Keys) {
			int missing = this[key] - other[key];
			if(missing > 0)
				result[key] = missing;
		}
		return result;
	}

	/// <summary>
	/// Set-like operation.  Adds the 2 together
	/// </summary>
	public CountDictionary<K> Union( IDictionary<K, int> other ) {
		var result = this.Clone();
		foreach(var key in other.Keys)
			result[key] += other[key];
		return result;
	}

	public void AddRange(IEnumerable<K> items) { foreach(var item in items) ++this[item]; }
	public void AddRange(IEnumerable<KeyValuePair<K,int>> items) { foreach(var pair in items) this[pair.Key] += pair.Value; }

	public void RemoveRange(IEnumerable<KeyValuePair<K,int>> items) { foreach(var pair in items) this[pair.Key] -= pair.Value; }

	public CountDictionary<K> Clone() {
		var clone = new CountDictionary<K>();
		foreach(var invader in Keys)
			clone[invader] = this[invader];
		return clone;
	}

	public bool HasSameValues(CountDictionary<K> other ) {
		foreach(var key in other.Keys) if(this[key] != other[key]) return false;
		foreach(var key in this.Keys) if(this[key] != other[key]) return false;
		return true;
	}

	public int Total => _inner.Values.Sum();

	#region IDictionary<Key,int> implementation
	public void Clear() => _inner.Clear();
	public OrderedDictionary<K, int>.KeyCollection Keys => _inner.Keys;
	ICollection<K> IDictionary<K, int>.Keys => _inner.Keys;
	public ICollection<int> Values => _inner.Values;
	/// <summary> Gets the # of Keys. </summary>
	public int Count => _inner.Count; // !!! rename this to KeyCount
	public bool IsReadOnly => false;
	public void Add( K key, int value ){ this[key]=value; }
	public bool ContainsKey( K key ) => _inner.ContainsKey(key);
	public bool Remove( K key ) => _inner.Remove( key );
	public bool TryGetValue( K key, [MaybeNullWhen( false )] out int value ){ value = this[key]; return true; }
	public void Add( KeyValuePair<K, int> item ) => this[item.Key] = item.Value;
	public bool Contains( KeyValuePair<K, int> item ) => ((ICollection<KeyValuePair<K, int>>)_inner).Contains( item );
	public void CopyTo( KeyValuePair<K, int>[] array, int arrayIndex ) => ((ICollection<KeyValuePair<K, int>>)_inner).CopyTo( array, arrayIndex );
	public bool Remove( KeyValuePair<K, int> item ) => ((ICollection<KeyValuePair<K, int>>)_inner).Remove( item );
	public IEnumerator<KeyValuePair<K, int>> GetEnumerator() => _inner.GetEnumerator();
	IEnumerator IEnumerable.GetEnumerator() => _inner.GetEnumerator();
	#endregion


	readonly OrderedDictionary<K,int> _inner;
}


public static class ExtendDictionary {

	static public CountDictionary<T> ToCountDict<T>(this Dictionary<T,int> inner) where T:notnull
		=> new CountDictionary<T>(inner);

	/// <summary>Gets all tokens that have a SpaceAbreviation</summary>
	/// <returns>([Key][count]) ordered alphabetically or '[none]' if empty</returns>
	/// <example>1C@3,1E@1,1T@2</example>
	static public string TokenSummary<T>( this CountDictionary<T> dict ) where T:ISpaceEntity {
		IToken[] abbrevTokens = dict.Keys
			.OfType<IToken>()
			.ToArray();
		return abbrevTokens.Length == 0 ? "[none]"
			: abbrevTokens
				.OrderBy( t => t.SpaceAbreviation )
				.Select( t => dict[(T)t] + t.SpaceAbreviation )
				.Join( "," );
	}

	/// <summary>
	/// Lists ALL tokens, not just IToken.
	/// </summary>
	static public string TokensVerbose( this CountDictionary<ISpaceEntity> dict ){
		var abbrevTokens = dict.Keys
			.ToArray();

		static string FriendlyName( ISpaceEntity t )
			=> t is IToken vis ? vis.SpaceAbreviation
			: t.GetType().Name;

		return abbrevTokens.Length == 0 ? "[none]"
			: abbrevTokens
				.Select(t=> new { num=dict[t], desc=FriendlyName(t)} )
				.OrderBy( x => x.desc )
				.Select( x => x.num + x.desc )
				.Join( "," );
		}

}