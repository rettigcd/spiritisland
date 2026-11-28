namespace SpiritIsland.NatureIncarnate;

public class ReclaimAllWithFire : SpiritAction, ICanAutoRun, ISerializableSelfCmd {
	public ReclaimAllWithFire()
		: base(
			"Reclaim All with Fire",
			spirit => {
				static bool HasFire( PowerCard c ) => 0 < c.Elements[Element.Fire]; 
				spirit.Hand.AddRange( spirit.DiscardPile.Where( HasFire ) );
				spirit.DiscardPile.RemoveAll( HasFire );
			}
		) { }

	#region Json

	const string Tag = "ReclaimAllWithFire";

	JsonArray ISerializableSelfCmd.ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> SelfCmdRegistry.Register( Tag, ( json, ctx ) => new ReclaimAllWithFire() );

	#endregion Json

}