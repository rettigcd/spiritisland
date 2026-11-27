using SpiritIsland.JaggedEarth;

namespace SpiritIsland.Tests.Spirits.ShiftingMemories;

/// <summary>
/// Intensify Through Understanding, Fire: "+1 Damage" for 1 prepared Fire (max 1 per Action), asked when the spirit's Power does Damage.
/// </summary>
public class IntensifyFireBoost_Tests {

	static (SoloGameState gs, ShiftingMemoryOfAges spirit, Space land) NewGame() {
		var spirit = new ShiftingMemoryOfAges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		IntensifyThroughUnderstanding.InitAspect( spirit );
		gs.AddIslandMod( new IntensifyThroughUnderstanding( spirit ) );
		spirit.PreparedElementMgr.PreparedElements[Element.Fire] = 1;
		Space land = gs.Board[5].ScopeSpace;
		land.Given_HasTokens( "4E@1" );
		return (gs, spirit, land);
	}

	static async Task Play3Damage( ShiftingMemoryOfAges spirit, Space land, Action<VirtualUser> answers ) {
		Task play = Task.Run( async () => {
			await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, spirit );
			await spirit.Target( land ).DamageInvaders( 3 );
		} );
		answers( new VirtualUser( spirit ) );
		await play.ShouldComplete( "damage" );
	}

	[Fact]
	public async Task AcceptingTheBoost_Does4Damage_AndSpendsTheFire() {
		var (_, spirit, land) = NewGame();

		await Play3Damage( spirit, land, user => {
			user.NextDecision.HasPromptPrefix( "Boost Damage from 3 to 4" ).Choose( "Yes, boost it!" );
			user.NextDecision.HasPrompt( "Damage (4 remaining)" ).ChooseFirst();
			user.NextDecision.HasPrompt( "Damage (3 remaining)" ).ChooseFirst();
			user.NextDecision.HasPrompt( "Damage (2 remaining)" ).ChooseFirst();
			user.NextDecision.HasPrompt( "Damage (1 remaining)" ).ChooseFirst();
		} );

		land.Sum( Human.Explorer ).ShouldBe( 0 );
		spirit.PreparedElementMgr.PreparedElements[Element.Fire].ShouldBe( 0 );
	}

	[Fact]
	public async Task DecliningTheBoost_Does3Damage_AndKeepsTheFire() {
		var (_, spirit, land) = NewGame();

		await Play3Damage( spirit, land, user => {
			user.NextDecision.HasPromptPrefix( "Boost Damage from 3 to 4" ).Choose( "No thanks" );
			user.NextDecision.HasPrompt( "Damage (3 remaining)" ).ChooseFirst();
			user.NextDecision.HasPrompt( "Damage (2 remaining)" ).ChooseFirst();
			user.NextDecision.HasPrompt( "Damage (1 remaining)" ).ChooseFirst();
		} );

		land.Sum( Human.Explorer ).ShouldBe( 1 );
		spirit.PreparedElementMgr.PreparedElements[Element.Fire].ShouldBe( 1 );
	}

	[Fact]
	public async Task TheBoost_AddsToTheBadlandsDamage() {
		var (_, spirit, land) = NewGame();
		land.Given_HasTokens( "6E@1" );
		land.Init( Token.Badlands, 1 );

		await Play3Damage( spirit, land, user => {
			user.NextDecision.HasPromptPrefix( "Boost Damage from 4 to 5" ).Choose( "Yes, boost it!" ); // 3 + 1 Badlands
			for( int remaining = 5; 0 < remaining; --remaining )
				user.NextDecision.HasPrompt( $"Damage ({remaining} remaining)" ).ChooseFirst();
		} );

		land.Sum( Human.Explorer ).ShouldBe( 1 ); // 5 of 6 damaged
		spirit.PreparedElementMgr.PreparedElements[Element.Fire].ShouldBe( 0 );
	}
}
