namespace SpiritIsland.Tests.Spirits.StarlightNS;

/// <summary>
/// Wood Seeks Growth, Humans Seek Freedom (Starlight innate, Slow, range 2 from presence). Tier 1 (3 Plant): "Choose a
/// Spirit with presence in target land. They gain a Power Card." Solo, the only spirit that can be chosen is the playing
/// spirit.
/// </summary>
public class WoodSeeksGrowthHumansSeekFreedom_Tests {

	const string Name = "Wood Seeks Growth, Humans Seek Freedom";
	const string TargetPrompt = "Wood Seeks Growth, Humans Seek Freedom: Target Space";
	const string ChoosePrompt = "Select spirit to gain a power card";

	static (SoloGameState gs, StarlightSeeksItsForm spirit, Space hub) NewGame() {
		var spirit = new StarlightSeeksItsForm();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.InitMinorDeck();
		gs.InitMajorDeck();
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 1 );
		spirit.Configure().Elements( "3 plant" );
		return (gs, spirit, hub);
	}

	[Fact]
	public async Task Tier1_ASpiritWithPresenceInTheLand_GainsAPowerCard() {
		var (_, spirit, hub) = NewGame();
		int hand = spirit.Hand.Count;

		await spirit.When_ResolvingInnate( Name, user => {
			user.NextDecision.HasPrompt( TargetPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( ChoosePrompt ).Choose( spirit.SpiritName );
			user.SelectsMinorDeck();
			user.SelectMinorPowerCard();
		} );

		spirit.Hand.Count.ShouldBe( hand + 1 );
	}

	[Fact]
	public async Task Tier1_TheChoiceMayBeDeclined() {
		var (_, spirit, hub) = NewGame();
		int hand = spirit.Hand.Count;

		await spirit.When_ResolvingInnate( Name, user => {
			user.NextDecision.HasPrompt( TargetPrompt ).Choose( hub.SpaceSpec.Label );
			user.NextDecision.HasPrompt( ChoosePrompt ).Choose( "Done" );
		} );

		spirit.Hand.Count.ShouldBe( hand );
	}

	[Fact]
	public async Task Tier1_WithNoSpiritWithPresenceInTheLand_NobodyIsChosen() {
		var (gs, spirit, hub) = NewGame();
		spirit.Presence.Lands.First().Init( spirit.Presence.Token, 0 );
		gs.Board[6].ScopeSpace.Init( spirit.Presence.Token, 1 ); // presence is in a land next to the target, not in it
		int hand = spirit.Hand.Count;

		await spirit.When_ResolvingInnate( Name, user =>
			user.NextDecision.HasPrompt( TargetPrompt ).Choose( hub.SpaceSpec.Label ) );

		spirit.Hand.Count.ShouldBe( hand );
	}


}
