namespace SpiritIsland.Serialization;

public class GameStateSerializationContext( GameState gameState ) : ISerializationContext {

	public int IndexOf( Spirit spirit ) => Array.IndexOf( gameState.Spirits, spirit );

	public Spirit SpiritAt( int index ) => gameState.Spirits[index];

	public SpaceSpec SpaceSpecByLabel( string label ) => FindSpaceSpec( label )
		?? throw new InvalidOperationException( $"No land labelled '{label}'" );

	public SpaceSpec SpaceSpecOrFakeByLabel( string label ) => FindSpaceSpec( label ) ?? new FakeSpace( label );

	/// <summary> A land on the island, or one woven into a land on the island (Weave Together the Fabric of Place detaches the
	/// original lands until time passes, but they keep their own pieces and mods, which may still refer to them). </summary>
	SpaceSpec? FindSpaceSpec( string label )
		=> gameState.SpaceSpecs_Unfiltered.FirstOrDefault( s => s.Label == label )
		?? gameState.SpaceSpecs_Unfiltered.OfType<MultiSpaceSpec>().SelectMany( m => m.OrigSpaces ).FirstOrDefault( s => s.Label == label );

	public Board BoardByName( string name ) => gameState.Island.Boards.First( b => b.Name == name );

	public InvaderSlot InvaderSlotByLabel( string label ) => gameState.InvaderDeck.ActiveSlots.First( s => s.Label == label );

	public Tokens_ForIsland Tokens => gameState.Tokens;
	public Healer Healer => gameState.Healer;
	public BlightCard BlightCard => gameState.BlightCard;

	#region ISpaceEntity lookup table (see ISerializationContext's remarks on InternSpaceEntity)

	public string InternSpaceEntity( ISpaceEntity entity ) {
		if( _keysByEntity.TryGetValue( entity, out string? existing ) ) return existing;

		ISerializationContext ctx = this;
		string kind;
		string baseKey;
		JsonNode? detail;
		switch( entity ) {
			case HumanToken humanToken:
				kind = "Human";
				baseKey = humanToken.ToString();
				detail = ctx.SerializeHumanTokenDetails( humanToken );
				break;
			// ISerializableSpaceEntity checked before ITokenClass - some types (e.g. a spirit's own
			// Incarna) implement both, and those are per-instance entities (register via
			// SpaceEntitySerialization), not shared process-wide singletons keyed by Label.
			case ISerializableSpaceEntity serializable:
				kind = "Entity";
				JsonArray fullJson = serializable.ToJson( this );
				baseKey = fullJson[0]!.GetValue<string>();
				detail = fullJson;
				break;
			case ITokenClass tokenClass:
				kind = "Class";
				baseKey = tokenClass.Label; // key IS the label - nothing else needs storing
				detail = null;
				break;
			default:
				throw new NotSupportedException( $"Don't know how to serialize ISpaceEntity of type {entity.GetType()}" );
		}

		string key = baseKey;
		for( int suffix = 2; _lookup.ContainsKey( key ); ++suffix )
			key = $"{baseKey}#{suffix}";

		_keysByEntity[entity] = key;
		_lookup[key] = detail is null ? new JsonArray( kind ) : new JsonArray( kind, detail );
		return key;
	}

	public ISpaceEntity ResolveSpaceEntity( string key ) {
		var entry = (JsonArray)_lookup[key]!;
		ISerializationContext ctx = this;
		return entry[0]!.GetValue<string>() switch {
			"Human" => ctx.DeserializeHumanTokenDetails( (JsonArray)entry[1]! ),
			"Class" => (ISpaceEntity)ctx.TokenClassByLabel( key ),
			"Entity" => ResolveEntity( key, (JsonArray)entry[1]! ),
			var kind => throw new NotSupportedException( $"Unknown ISpaceEntity kind '{kind}'" )
		};
	}

	/// <summary>
	/// One instance per key: an entity that sits on several spaces (Ocean's Drowning is on every board's ocean) has to come back as the one instance,
	/// not a copy for each space, or the next save would count them as different entities.
	/// </summary>
	ISpaceEntity ResolveEntity( string key, JsonArray detail ) {
		if( _resolved.TryGetValue( key, out ISpaceEntity? known ) ) return known;
		var entity = (ISpaceEntity)SpaceEntitySerialization.Deserialize( detail, this );
		_resolved[key] = entity;
		_keysByEntity.TryAdd( entity, key );
		return entity;
	}

	public JsonObject LookupTableToJson() {
		var obj = new JsonObject();
		foreach( var (key, entry) in _lookup )
			obj[key] = entry.DeepClone();
		return obj;
	}

	public void LoadLookupTable( JsonObject json ) {
		_resolved.Clear();
		foreach( var (key, entry) in json )
			_lookup[key] = entry!.DeepClone();
	}

	readonly Dictionary<ISpaceEntity, string> _keysByEntity = [];
	readonly Dictionary<string, JsonNode> _lookup = [];
	readonly Dictionary<string, ISpaceEntity> _resolved = [];

	#endregion

}
