using SpiritIsland.Horizons;

namespace SpiritIsland.Tests.Spirits.RisingHeatNS;

/// <summary>
/// Blistering Heat (Rising Heat): "At your Sacred Site, Invaders have -1 Health (min 1)."
/// Found by the self-play runner: a damaged Town pushed into the Sacred Site, which the -1 kills, was destroyed before it had
/// arrived ("Cannot remove 1 ... tokens because there aren't that many").
/// </summary>
public class BlisteringHeat_Tests {

	[Fact]
	public async Task ADamagedTown_PushedIntoTheSacredSite_IsDestroyed() {
		var spirit = new RisingHeatOfStoneAndSand();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		ActionScope.Initialize( gs.RootScope );
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space site = gs.Board[5].ScopeSpace;
		site.Given_ClearTokens();
		site.Init( spirit.Presence.Token, 2 ); // a Sacred Site
		Space from = site.Adjacent_Existing.First( a => !a.SpaceSpec.IsOcean );
		from.Given_ClearTokens();
		HumanToken hurtTown = from.GetDefault( Human.Town ).AddDamage( 1 );
		from.Adjust( hurtTown, 1 );

		await TwoSpiritGame.Play( spirit, () => hurtTown.On( from ).MoveTo( site ) );

		from.Sum( Human.Town ).ShouldBe( 0 );
		site.Sum( Human.Town ).ShouldBe( 0 );
	}

	[Fact]
	public async Task AHealthyTown_PushedIntoTheSacredSite_HasOneLessHealth() {
		var spirit = new RisingHeatOfStoneAndSand();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		ActionScope.Initialize( gs.RootScope );
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space site = gs.Board[5].ScopeSpace;
		site.Given_ClearTokens();
		site.Init( spirit.Presence.Token, 2 );
		Space from = site.Adjacent_Existing.First( a => !a.SpaceSpec.IsOcean );
		from.Given_ClearTokens();
		HumanToken town = from.GetDefault( Human.Town );
		from.Adjust( town, 1 );

		await TwoSpiritGame.Play( spirit, () => town.On( from ).MoveTo( site ) );

		site.HumanOfTag( Human.Town ).Single().RemainingHealth.ShouldBe( 1 );
	}
}
