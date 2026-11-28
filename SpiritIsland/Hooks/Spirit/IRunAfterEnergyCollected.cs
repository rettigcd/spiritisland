namespace SpiritIsland;

/// <summary>
/// A spirit mod that acts each time the spirit collects its energy (at the end of Growth), right after the energy is added. Unlike a handler
/// added to <see cref="Spirit.EnergyCollected"/> at run time, a mod is saved with the spirit (see <see cref="ISerializableSpiritMod"/>).
/// </summary>
public interface IRunAfterEnergyCollected : ISpiritMod {
	void EnergyWasCollected( Spirit spirit );
}
