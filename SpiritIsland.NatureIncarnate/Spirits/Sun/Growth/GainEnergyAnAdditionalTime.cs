namespace SpiritIsland.NatureIncarnate;

public class GainEnergyAnAdditionalTime : SpiritAction, ICanAutoRun {

	public GainEnergyAnAdditionalTime():base( "Gain Energy an additional time" ) { }

	public override Task ActAsync(Spirit self) {
		self.Mods.Add( new GainEnergyAgain() );
		return Task.CompletedTask;
	}

	/// <summary>
	/// Gains the energy once more when the spirit next collects its energy, then is gone. A mod, not a handler on EnergyCollected, so that
	/// a save between this action and the end of Growth keeps it.
	/// </summary>
	internal class GainEnergyAgain : IRunAfterEnergyCollected, ISerializableSpiritMod {

		void IRunAfterEnergyCollected.EnergyWasCollected( Spirit spirit ) {
			spirit.Energy += spirit.EnergyPerTurn;
			spirit.Mods.Remove( this );
		}

		JsonArray ISerializableSpiritMod.ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

		const string Tag = "GainEnergyAgain";

		[ModuleInitializer]
		internal static void RegisterSerialization()
			// (restoring onto a game that already has it, such as a rollback, must not add a second one)
			=> SpiritModRegistry.Register( Tag, ( spirit, json, ctx ) => {
				if( !spirit.Mods.OfType<GainEnergyAgain>().Any() ) spirit.Mods.Add( new GainEnergyAgain() );
			} );
	}
}
