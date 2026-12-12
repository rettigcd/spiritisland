namespace SpiritIsland;

/// <summary> Base for dynamic Defend tokens - THIS ROUND ONLY. </summary>
public abstract class DefendToken(TokenVariety variety) : DynamicToken(variety) {

	protected DefendToken(string badge) : this(new TokenVariety(Token.Defend, badge)) {}

	protected string Badge => ((IToken)Variety).Badge;

	/// <summary> Saving: a reference to the Defend token, so loading gets back the very token already on the board. </summary>
	protected JsonNode VarietyToJson( ISerializationContext ctx ) => ctx.InternSpaceEntity( Variety );

	/// <summary>
	/// Loading: the token saved by <see cref="VarietyToJson"/>. A new token would leave the loaded one on the board, never updated,
	/// beside the new one (Defend counted twice). Saves from before this have only the badge: those get a new token.
	/// </summary>
	protected static TokenVariety VarietyFromJson( JsonArray json, int index, string badge, ISerializationContext ctx )
		=> index < json.Count ? (TokenVariety)ctx.ResolveSpaceEntity( json[index]!.GetValue<string>() ) : new TokenVariety( Token.Defend, badge );
}

/// <summary> Defend equal to a spirit's presence count in the land. </summary>
public class PresenceCountDefend(SpiritPresence presence, TokenVariety variety) : DefendToken(variety), ISerializableSpaceEntity {

	public PresenceCountDefend(SpiritPresence presence, string badge) : this(presence, new TokenVariety(Token.Defend, badge)) {}

	protected override int GetCount(Space space) => presence.CountOn(space);

	// Resolved via spirit.Presence rather than needing a way to construct/hold a SpiritPresence
	// standalone - a spirit always has exactly one, so an index is all that's needed.
	JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx )
		=> new JsonArray( Tag, ctx.IndexOf( presence.Token.Self ), Badge, VarietyToJson( ctx ) );

	const string Tag = "PresenceCountDefend";

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> SpaceEntitySerialization.Register( Tag, ( json, ctx )
			=> new PresenceCountDefend( ctx.SpiritAt( (int)json[1]! ).Presence, VarietyFromJson( json, 3, json[2]!.GetValue<string>(), ctx ) ) );
}
