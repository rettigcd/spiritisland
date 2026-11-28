namespace SpiritIsland.NatureIncarnate;

/// <summary>
/// Allows already-placed Incarna to be moved
/// </summary>
public class MoveOnlyIncarna( int range ) 
	: SpiritAction( "Move Incarna - Range "+range ), ISerializableSelfCmd
{

	public int Range { get; } = range;

	public override async Task ActAsync( Spirit self ) {
		var incarna = self.Incarna;
		if(!incarna.IsPlaced) return; // not on board, don't add

		var space = incarna.Space;
		await new TokenMover(self,"Move",space,space.Range(Range).ToArray())
			.UseQuota(new Quota().AddGroup( 1, incarna ))
			.DoUpToN();
	}

	#region Json

	const string Tag = "MoveOnlyIncarna";

	JsonArray ISerializableSelfCmd.ToJson( ISerializationContext ctx ) => new JsonArray( Tag, Range );

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> SelfCmdRegistry.Register( Tag, ( json, ctx ) => new MoveOnlyIncarna( json[1]!.GetValue<int>() ) );

	#endregion Json

}