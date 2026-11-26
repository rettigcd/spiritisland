using SpiritIsland.FeatherAndFlame;

namespace SpiritIsland.Tests.Spirits;

/// <summary>
/// Exaltation of the Transforming Flame (Heart innate, Fast, targets another spirit). Tier 1: target Spirit may Forget a
/// Power Card to gain a Power Card and 1 of Any Element. Tier 2: it may pay 1 Energy to Replace 1 Blight with 1 Badlands
/// in one of its lands. Tier 3: it may Replace 1 Explorer with 1 Beasts in one of its lands. "You may do likewise" each
/// time. Solo, the target is the playing spirit, so both parts are Self's.
/// </summary>
public class ExaltationOfTheTransformingFlame_Tests {

	const string ForgetPrompt = "Gain Power Card + ANY Element by Forgetting a Power Card";
	const string BlightPrompt = "Pay 1 Energy to replace Blight with Badlands";
	const string ExplorerPrompt = "Replace Explorer with Beast";

	/// <summary> A spirit with presence on the hub, which has 2 Blight and 2 Explorers; some Energy and a minor deck. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub) NewGame() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.InitMinorDeck();
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		hub.Given_HasTokens( "2B,2E@1" );
		spirit.Energy = 5;
		return (gs, spirit, hub);
	}

	[Fact]
	public async Task Tier2_TheTarget_AndThePlayer_MayEachPay1EnergyToReplaceBlightWithBadlands() {
		var (_, spirit, hub) = NewGame();
		int badlands = hub.Sum( Token.Badlands );

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheTransformingFlame.Option2( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( BlightPrompt ).Choose( $"Blight on {hub.SpaceSpec.Label}" ); // as the target
			user.NextDecision.HasPrompt( BlightPrompt ).Choose( $"Blight on {hub.SpaceSpec.Label}" ); // as the player
		} );

		hub.Blight.Count.ShouldBe( 0 );
		hub.Sum( Token.Badlands ).ShouldBe( badlands + 2 );
		spirit.Energy.ShouldBe( 3 );
	}

	[Fact]
	public async Task Tier2_WithoutEnergy_NothingIsOffered_AndEitherPartMayDecline() {
		var (_, spirit, hub) = NewGame();
		spirit.Energy = 1; // enough for only one of them

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheTransformingFlame.Option2( spirit.Target( spirit ) ),
			user => user.NextDecision.HasPrompt( BlightPrompt ).Choose( $"Blight on {hub.SpaceSpec.Label}" ) ); // the second part has no Energy

		hub.Blight.Count.ShouldBe( 1 );
		spirit.Energy.ShouldBe( 0 );
	}

	[Fact]
	public async Task Tier3_TheTarget_AndThePlayer_MayEachReplaceAnExplorerWithABeast() {
		var (_, spirit, hub) = NewGame();
		int beasts = hub.Beasts.Count;

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheTransformingFlame.Option3( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ExplorerPrompt ).Choose( $"E@1 on {hub.SpaceSpec.Label}" );
			user.NextDecision.HasPrompt( ExplorerPrompt ).Choose( "Done" );
		} );

		hub.Sum( Human.Explorer ).ShouldBe( 1 );
		hub.Beasts.Count.ShouldBe( beasts + 1 );
	}

	[Fact]
	public async Task Tier1_TheTargetMayForgetACardToGainACardAndAnyElement() {
		var (_, spirit, _) = NewGame();
		int hand = spirit.Hand.Count;
		int any = spirit.Elements[Element.Any];

		await TwoSpiritGame.Play( spirit, () => ExaltationOfTheTransformingFlame.Option1( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( ForgetPrompt ).Choose( "Yes, Forget Power Card" ); // as the target
			user.SelectCardToForget();
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
			user.NextDecision.HasPrompt( ForgetPrompt ).Choose( "No Thanks." ); // as the player
		} );

		spirit.Hand.Count.ShouldBe( hand ); // forgot 1, gained 1
		spirit.Elements[Element.Any].ShouldBe( any + 1 );
		spirit.ForgottenCards.Count.ShouldBe( 1 );
	}


}
