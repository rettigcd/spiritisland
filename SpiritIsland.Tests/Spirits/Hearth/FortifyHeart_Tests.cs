#nullable enable
namespace SpiritIsland.Tests.Spirits.Hearth;

/// <summary>
/// Fortify Heart and Hearth: Dahan have +4 Health while in Hearth's lands, and lose it when they leave.
/// Found by the self-play runner (Hearth Vigil): destroying a Dahan whose damage only the bonus was holding up
/// destroyed it twice, leaving a Dahan count of -1 on the land.
/// </summary>
public class FortifyHeart_Tests {

	static (Space land, HumanToken hurtDahan) Given_ADahanKeptAliveOnlyByTheBonus( NatureIncarnate.HearthVigil spirit ) {
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		ActionScope.Initialize( gs.RootScope );
		Space land = gs.Board[5].ScopeSpace;
		land.Given_ClearTokens();
		land.Init( spirit.Presence.Token, 1 );
		// 2 Health + 4 bonus, 5 Damage: 1 Health left, less than the bonus.
		HumanToken hurtDahan = land.GetDefault( Human.Dahan ).AddHealth( 4 ).AddDamage( 5 );
		land.Adjust( hurtDahan, 1 );
		return (land, hurtDahan);
	}

	[Fact]
	public async Task DestroyingIt_DestroysItOnce() {
		var spirit = new NatureIncarnate.HearthVigil();
		var (land, hurtDahan) = Given_ADahanKeptAliveOnlyByTheBonus( spirit );

		await TwoSpiritGame.Play( spirit, () => land.Dahan.Destroy( 1, hurtDahan ) );

		land.HumanOfTag( Human.Dahan ).ShouldBeEmpty();
		land.Sum( Human.Dahan ).ShouldBe( 0 );
	}

	[Fact]
	public async Task MovingItOut_DestroysIt_AndNothingArrives() {
		var spirit = new NatureIncarnate.HearthVigil();
		var (land, hurtDahan) = Given_ADahanKeptAliveOnlyByTheBonus( spirit );
		Space next = land.Adjacent_Existing.First( a => !a.SpaceSpec.IsOcean );
		next.Given_ClearTokens();

		await TwoSpiritGame.Play( spirit, () => hurtDahan.On( land ).MoveTo( next ) );

		land.Sum( Human.Dahan ).ShouldBe( 0 );
		next.Sum( Human.Dahan ).ShouldBe( 0 );
	}
}
