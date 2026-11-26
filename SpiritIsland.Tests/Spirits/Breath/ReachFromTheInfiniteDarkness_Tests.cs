using System.Text.RegularExpressions;
using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Spirits.Breath;

/// <summary>
/// Solo-game behaviour of Reach From the Infinite Darkness. Abduct up to 2 presence (of any Spirits, with permission) to
/// the Endless Dark; each spirit whose presence is there gets +1 range on all its powers (this turn) for each presence
/// abducted. Playing solo, the owner is the playing spirit, so no permission is asked.
/// </summary>
public class ReachFromTheInfiniteDarkness_Tests {

	static string Prompt( int remaining ) => $"Abduct Presence for +1 Range for all powers ({remaining} remaining)";

	static (SoloGameState gs, Spirit spirit) NewGame() {
		var spirit = new BreathOfDarknessDownYourSpine();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		// plenty of presence to pick from, on 3 different lands
		foreach( var space in new[] { 4, 5, 6 } )
			gs.Board[space].ScopeSpace.Init( spirit.Presence.Token, 1 );
		return (gs, spirit);
	}

	static int InEndlessDark( Spirit spirit ) => EndlessDark.Space.ScopeSpace[spirit.Presence.Token];

	static int RangeExtensions( Spirit spirit, GameState gs )
		=> Regex.Matches( spirit.PowerRangeCalc.ToJson( new GameStateSerializationContext( gs ) ).ToJsonString(), @"""RangeExtender"",(\d+)" )
			.Sum( m => int.Parse( m.Groups[1].Value ) ); // the total range added

	[Fact]
	public async Task AbductsTwoPresence_ToTheEndlessDark_AndGainsOneRangeForEach() {
		var (gs, spirit) = NewGame();
		int before = RangeExtensions( spirit, gs );

		await spirit.When_ResolvingCard<ReachFromTheInfiniteDarkness>( user => {
			user.NextDecision.HasPrompt( Prompt( 2 ) ).Choose( "BoDDYS on A4" );
			user.NextDecision.HasPrompt( Prompt( 1 ) ).Choose( "BoDDYS on A5" );
		} );

		InEndlessDark( spirit ).ShouldBe( 2 );
		RangeExtensions( spirit, gs ).ShouldBe( before + 2 );
		gs.Board[4].ScopeSpace[spirit.Presence.Token].ShouldBe( 0 ); // the picked presence left its lands
		gs.Board[5].ScopeSpace[spirit.Presence.Token].ShouldBe( 0 );
		gs.Board[6].ScopeSpace[spirit.Presence.Token].ShouldBe( 1 ); // the one not picked stayed
	}

	[Fact]
	public async Task PresenceAlreadyInTheEndlessDark_IsNotOffered_ItIsNotOnTheIsland() {
		var (gs, spirit) = NewGame();
		int before = RangeExtensions( spirit, gs );

		await spirit.When_ResolvingCard<ReachFromTheInfiniteDarkness>( user => {
			user.NextDecision.HasPrompt( Prompt( 2 ) ).Choose( "BoDDYS on A4" );
			user.NextDecision.HasPrompt( Prompt( 1 ) ).HasOptions( "BoDDYS on A3,BoDDYS on A8,BoDDYS on A5,BoDDYS on A6,BoDDYS- on A3,Done" ).Choose( "Done" ); // the presence in the Endless Dark can't be picked again
		} );

		InEndlessDark( spirit ).ShouldBe( 1 );
		RangeExtensions( spirit, gs ).ShouldBe( before + 1 );
	}

	[Fact]
	public async Task SayingDoneAfterTheFirst_AbductsOnlyOne() {
		var (gs, spirit) = NewGame();
		int before = RangeExtensions( spirit, gs );

		await spirit.When_ResolvingCard<ReachFromTheInfiniteDarkness>( user => {
			user.NextDecision.HasPrompt( Prompt( 2 ) ).ChooseFirst();
			user.NextDecision.HasPrompt( Prompt( 1 ) ).Choose( "Done" );
		} );

		InEndlessDark( spirit ).ShouldBe( 1 );
		RangeExtensions( spirit, gs ).ShouldBe( before + 1 );
	}

	[Fact]
	public async Task SayingDoneAtOnce_AbductsNothing_AndGivesNoBonus() {
		var (gs, spirit) = NewGame();
		int before = RangeExtensions( spirit, gs );

		await spirit.When_ResolvingCard<ReachFromTheInfiniteDarkness>( user => {
			user.NextDecision.HasPrompt( Prompt( 2 ) ).Choose( "Done" );
		} );

		InEndlessDark( spirit ).ShouldBe( 0 );
		RangeExtensions( spirit, gs ).ShouldBe( before );
	}

	[Fact]
	public async Task TheRangeBonus_EndsWhenTimePasses() {
		var (gs, spirit) = NewGame();
		var original = spirit.PowerRangeCalc;

		await spirit.When_ResolvingCard<ReachFromTheInfiniteDarkness>( user => {
			user.NextDecision.HasPrompt( Prompt( 2 ) ).ChooseFirst();
			user.NextDecision.HasPrompt( Prompt( 1 ) ).Choose( "Done" );
		} );
		spirit.PowerRangeCalc.ShouldNotBeSameAs( original );

		await gs.TriggerTimePasses();

		spirit.PowerRangeCalc.ShouldBeSameAs( original );
	}


}
