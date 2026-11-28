namespace SpiritIsland.BranchAndClaw;

public class BackAgainstTheWall : BlightCard {

	public BackAgainstTheWall():base("Back Against the Wall", "Every Spirit Phase each Spirit gains +1 Energy and +1 Card Play.", 2 ) { }

	public override IActOn<GameState> Immediately => Cmd.ForEachSpirit( BoostEnergyAndCardPlayEachSpiritPhase );

	static SpiritAction BoostEnergyAndCardPlayEachSpiritPhase => new SpiritAction(
		"Each spirit phase, Gain +1 energy and +1 card play", 
		self => self.Mods.Add( new BoostEnergyAndCardPlay() )
	);

	/// <summary> A mod (not a handler on EnergyCollected) so that it is saved with the spirit. </summary>
	class BoostEnergyAndCardPlay : IRunAfterEnergyCollected, ISerializableSpiritMod {

		void IRunAfterEnergyCollected.EnergyWasCollected( Spirit spirit ) {
			spirit.Energy++;
			spirit.TempCardPlayBoost++;
		}

		JsonArray ISerializableSpiritMod.ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

		public const string Tag = "BackAgainstTheWall";
	}

	[ModuleInitializer]
	internal static void RegisterSerialization() {
		BlightCardRegistry.Register( nameof( BackAgainstTheWall ), ( json, ctx ) => new BackAgainstTheWall() );
		// (restoring onto a game that already has it, such as a rollback, must not add a second one)
		SpiritModRegistry.Register( BoostEnergyAndCardPlay.Tag, ( spirit, json, ctx ) => {
			if( !spirit.Mods.OfType<BoostEnergyAndCardPlay>().Any() ) spirit.Mods.Add( new BoostEnergyAndCardPlay() );
		} );
	}

}