namespace SpiritIsland;


public class BlightTokenBinding( Space space ) : TokenBinding( space, Token.Blight ) {

	/// <summary> Allows Power Cards to block blight on this space. </summary>
	public void Block() => _space.Init( new BlockBlightToken(), 1 );

	public override async Task AddAsync( int count, AddReason reason = AddReason.Added ) {
		await _space.AddAsync( Token.Blight, count, reason );
	}

}

public class BlockBlightToken : ISpaceEntity, IModifyAddingToken, IEndWhenTimePasses, ISerializableSpaceEntity {
	public Task ModifyAddingAsync( AddingTokenArgs args ) {
		if(args.Token == Token.Blight && args.Reason != AddReason.MovedTo) // added, not pushed or gathered in (a move's count can't change); as for Vitality
			args.Count = 0;
		return Task.CompletedTask;
	}

	JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

	const string Tag = "BlockBlightToken";

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> SpaceEntitySerialization.Register( Tag, ( json, ctx ) => new BlockBlightToken() );
}
