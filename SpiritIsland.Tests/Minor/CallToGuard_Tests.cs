#nullable enable
namespace SpiritIsland.Tests.Minor;

/// <summary>
/// Call to Guard's second option: "After Invaders are added or moved to target land, 1 Damage to each added or moved Invader."
/// Found by the self-play runner: Blight added to the land was cast to an Invader (InvalidCastException).
/// </summary>
public class CallToGuard_Tests {

	static (Spirit spirit, Space land) Guarded() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		Space land = gs.Board[5].ScopeSpace;
		land.Given_ClearTokens();
		land.Adjust( new SpiritIsland.JaggedEarth.CallToGuard.DamageNewInvaders(), 1 );
		return (spirit, land);
	}

	[Fact]
	public async Task BlightAdded_IsIgnored() {
		var (spirit, land) = Guarded();
		await TwoSpiritGame.Play( spirit, () => land.AddAsync( Token.Blight, 1 ) );
		land[Token.Blight].ShouldBe( 1 );
	}

	[Fact]
	public async Task InvaderLosingStrife_IsNotAdded() {
		var (spirit, land) = Guarded();
		land.Given_HasTokens( "1C@3^" );
		await TwoSpiritGame.Play( spirit, () => land.Remove1StrifeFromAsync( land.HumanOfTag( Human.City ).Single(), 1 ) );
		land.HumanOfTag( Human.City ).Single().Damage.ShouldBe( 0 ); // the city was already here: replaced, not added
	}

	[Fact]
	public async Task EachAddedInvader_TakesOneDamage() {
		var (spirit, land) = Guarded();
		await TwoSpiritGame.Play( spirit, () => land.AddDefaultAsync( Human.Explorer, 2 ) );
		land.Sum( Human.Explorer ).ShouldBe( 0 );
	}
}
