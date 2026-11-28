namespace SpiritIsland;

/// <summary>
/// Generic implementation class used for marking Explores, Builds, and Ravages.
/// </summary>
public class InvaderActionToken( string label ) : ISpaceEntity, ISerializableSpaceEntity {
	public string Label { get; } = label;


	// Fake Tokens that are not visible.
	static readonly public InvaderActionToken DoExplore = new InvaderActionToken("Explore");
	static readonly public InvaderActionToken DoBuild = new InvaderActionToken("Build");
	static readonly public InvaderActionToken DoRavage = new InvaderActionToken("Ravage");

	// DoExplore/DoBuild/DoRavage are stable singletons used as dictionary keys throughout the codebase, so FromJson resolves
	// their labels back to them (a fresh instance would be a different key: a card that was started and then saved would
	// lose its action tokens). Any other label gets a new instance.
	JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx ) => new JsonArray( Tag, Label );

	const string Tag = "InvaderActionToken";

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> SpaceEntitySerialization.Register( Tag, ( json, ctx ) => json[1]!.GetValue<string>() switch {
			"Explore" => DoExplore,
			"Build" => DoBuild,
			"Ravage" => DoRavage,
			string other => new InvaderActionToken( other ),
		} );

}