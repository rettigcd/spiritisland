#nullable enable
namespace SpiritIsland.Tests.Major;

/// <summary>
/// Melt Earth into Quicksand: "After Invaders / Dahan are Moved into target land, Destroy them."
/// Found by the self-play runner (Hearth Vigil, seed 83, `rules2+reclaim+site`): the piece that had moved in was no
/// longer there when Quicksand acted, and destroying it threw. Quicksand also destroyed pieces built or added there.
/// </summary>
public class MeltEarthIntoQuicksand_Tests {

	static (Space from, Space land) Given_Quicksand( Spirit spirit, bool spiritIsThere = false ) {
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		ActionScope.Initialize( gs.RootScope );
		Space land = gs.Board[5].ScopeSpace;
		Space from = land.Adjacent_Existing.First( a => !a.SpaceSpec.IsOcean );
		land.Given_ClearTokens();
		from.Given_ClearTokens();
		if( spiritIsThere ) land.Init( spirit.Presence.Token, 1 ); // before the Quicksand, as in play
		land.Adjust( new JaggedEarth.MeltEarthIntoQuicksand.Quicksand(), 1 );
		return (from, land);
	}

	[Fact]
	public async Task MovedInDahan_IsDestroyed() {
		var spirit = new RiverSurges();
		var (from, land) = Given_Quicksand( spirit );
		from.Given_HasTokens( "1D@2" );

		await TwoSpiritGame.Play( spirit, () => from.HumanOfTag( Human.Dahan ).Single().On( from ).MoveTo( land ) );

		land.Sum( Human.Dahan ).ShouldBe( 0 );
	}

	[Fact]
	public async Task MovedInDahan_FortifiedByHearth_IsDestroyed() {
		var spirit = new NatureIncarnate.HearthVigil();
		var (from, land) = Given_Quicksand( spirit, spiritIsThere: true ); // Dahan arriving in Hearth's land gain +4 Health
		from.Given_HasTokens( "1D@2" );

		await TwoSpiritGame.Play( spirit, () => from.HumanOfTag( Human.Dahan ).Single().On( from ).MoveTo( land ) );

		land.Sum( Human.Dahan ).ShouldBe( 0 );
	}

	[Fact]
	public async Task AddedInvader_IsNotDestroyed() {
		var spirit = new RiverSurges();
		var (_, land) = Given_Quicksand( spirit );

		await TwoSpiritGame.Play( spirit, () => land.AddDefaultAsync( Human.Town, 1 ) ); // e.g. built: not moved

		land.Sum( Human.Town ).ShouldBe( 1 );
	}
}
