namespace SpiritIsland.Tests.Spirits.StarlightNS;

public class StarlightTracks_Tests {

	[Fact]
	public void EachStarlight_HasItsOwnGrowthSlots() {
		// Found by the self-play runner: the "so1".."so4" slots were static, shared by every Starlight in the process, and
		// revealing "so3" gives it an element. So one game's element showed up in other games, and saved games replayed
		// differently.
		static Track[] Slots( Spirit s ) => [.. s.Presence.Energy.Slots, .. s.Presence.CardPlays.Slots];
		Track[] a = Slots( new StarlightSeeksItsForm() );
		Track[] b = Slots( new StarlightSeeksItsForm() );

		foreach( string code in new[] { "so1", "so2", "so3", "so4" } )
			a.Single( t => t.Code == code ).ShouldNotBeSameAs( b.Single( t => t.Code == code ), code );
	}

	[Fact]
	public async Task RevealingTheTwoEnergySlot_GivesTwoEnergyATurn() {
		var gs = new SoloGameState( new StarlightSeeksItsForm(), Boards.A );
		gs.Initialize();
		Spirit spirit = gs.Spirit;
		spirit.Presence.EnergyPerTurn.ShouldBe( 1 );

		Track two = spirit.Presence.Energy.RevealOptions.Single( t => t.Energy == 2 );
		await spirit.Presence.Energy.RevealAsync( two );

		spirit.Presence.EnergyPerTurn.ShouldBe( 2 );
	}

	[Fact]
	public async Task TakingPresenceFromTheTwoEnergySlot_GivesTwoEnergyATurn() {
		// Found by the self-play runner: taking presence from a slot reveals it in the inner track, and the compound track
		// didn't pass that on, so Starlight's Energy and card plays never grew and its slots' effects never ran.
		var gs = new SoloGameState( new StarlightSeeksItsForm(), Boards.A );
		gs.Initialize();
		Spirit spirit = gs.Spirit;

		Track two = spirit.Presence.Energy.RevealOptions.Single( t => t.Energy == 2 );
		var (removed, notify) = await two.SourceAsync( spirit.Presence.Token, 1 ); // as placing presence from the slot does
		await notify( removed );

		spirit.Presence.Energy.Revealed.ShouldContain( two );
		spirit.Presence.EnergyPerTurn.ShouldBe( 2 );
	}

	[Fact]
	public async Task TakingPresenceFromAGainEnergySlot_GainsTheEnergy() {
		var gs = new SoloGameState( new StarlightSeeksItsForm(), Boards.A );
		gs.Initialize();
		Spirit spirit = gs.Spirit;
		int before = spirit.Energy;

		Track gain = spirit.Presence.Energy.RevealOptions.First( t => t.Code == "Gain 1 Energy (energy track)" );
		var (removed, notify) = await gain.SourceAsync( spirit.Presence.Token, 1 );
		await notify( removed );

		spirit.Energy.ShouldBe( before + 1 );
	}

}
