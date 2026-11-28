namespace SpiritIsland.NatureIncarnate;

public class EmpowerIncarna : SpiritAction, ICanAutoRun, ISerializableSelfCmd {
	public EmpowerIncarna():base( "Empower Incarna" ) { }
	public override Task ActAsync( Spirit self ) {
		self.Incarna.Empowered = true;
		return Task.CompletedTask;
	}

	#region Json

	const string Tag = "EmpowerIncarna";

	JsonArray ISerializableSelfCmd.ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> SelfCmdRegistry.Register( Tag, ( json, ctx ) => new EmpowerIncarna() );

	#endregion Json

}
