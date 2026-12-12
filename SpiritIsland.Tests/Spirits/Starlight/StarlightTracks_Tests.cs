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

}
