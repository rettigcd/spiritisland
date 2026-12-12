#nullable enable
namespace SpiritIsland.Tests.Core;

/// <summary>
/// Rules Reference: "a replaced Invader keeps any Damage it had", and a piece whose Damage reaches its Health is destroyed.
/// Found by the self-play runner (Dissolve the Bonds of Kinship): replacing a damaged Dahan with an Explorer made a dead
/// Explorer, which the space refused to hold ("We don't store dead counts").
/// </summary>
public class ReplaceKeepsDamage_Tests {

	[Fact]
	public async Task ADamagedDahan_ReplacedByAnExplorer_IsDestroyed() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		ActionScope.Initialize( gs.RootScope );
		Space land = gs.Board[5].ScopeSpace;
		land.Given_ClearTokens();
		HumanToken hurtDahan = land.GetDefault( Human.Dahan ).AddDamage( 1 );
		land.Adjust( hurtDahan, 1 );

		await TwoSpiritGame.Play( spirit, () => land.ReplaceHumanAsync( hurtDahan, Human.Explorer ) );

		land.Sum( Human.Dahan ).ShouldBe( 0 );
		land.Sum( Human.Explorer ).ShouldBe( 0 );
	}

	[Fact]
	public async Task ADamagedTown_ReplacedByACity_KeepsItsDamage() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		ActionScope.Initialize( gs.RootScope );
		Space land = gs.Board[5].ScopeSpace;
		land.Given_ClearTokens();
		HumanToken hurtTown = land.GetDefault( Human.Town ).AddDamage( 1 );
		land.Adjust( hurtTown, 1 );

		await TwoSpiritGame.Play( spirit, () => land.ReplaceHumanAsync( hurtTown, Human.City ) );

		land.HumanOfTag( Human.City ).Single().Damage.ShouldBe( 1 );
	}
}
