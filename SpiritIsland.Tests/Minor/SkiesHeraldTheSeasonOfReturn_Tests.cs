namespace SpiritIsland.Tests.Minor;

/// <summary>
/// Skies Herald the Season of Return: "A Spirit with Presence on target board may add 1 of their Destroyed Presence.
/// Gather up to 2 Dahan. Push 1 Blight." Fast, range 1 from presence. The playing spirit chooses which spirit.
/// </summary>
public class SkiesHeraldTheSeasonOfReturn_Tests {

	const string SpiritPrompt = "Select Spirit to add Destroyed Presence";

	[Fact]
	public async Task TheChosenSpirit_AddsADestroyedPresence_ToTheTargetLand_WithoutBeingAsked() {
		var (gs, self, other) = TwoSpiritGame.New( new RiverSurges() );
		Space land = gs.Island.Boards[0][5].ScopeSpace;
		gs.Island.Boards[0][8].ScopeSpace.Init( other.Presence.Token, 1 ); // presence on the board
		other.Presence.Destroyed.Count = 1;
		int presence = land[other.Presence.Token];

		await TwoSpiritGame.Play( self, () => SkiesHeraldTheSeasonOfReturn.ActAsync( self.Target( land ) ), user =>
			// only the playing spirit is ever asked: the other spirit has no choice (the presence goes in the target land)
			user.NextDecision.HasPrompt( "Gather up to (2)" ).Choose( "Done" ) );

		land[other.Presence.Token].ShouldBe( presence + 1 );
		other.Presence.Destroyed.Count.ShouldBe( 0 );
	}

	[Fact]
	public async Task WhenSeveralSpiritsQualify_ThePlayingSpiritChoosesWhich() {
		var (gs, self, other) = TwoSpiritGame.New( null, new RiverSurges() ); // (different spirit names, so they can be chosen by name)
		Space land = gs.Island.Boards[0][5].ScopeSpace;
		gs.Island.Boards[0][8].ScopeSpace.Init( self.Presence.Token, 1 );
		gs.Island.Boards[0][8].ScopeSpace.Init( other.Presence.Token, 1 );
		self.Presence.Destroyed.Count = 1;
		other.Presence.Destroyed.Count = 1;
		int selfPresence = land[self.Presence.Token];
		int otherPresence = land[other.Presence.Token];

		await TwoSpiritGame.Play( self, () => SkiesHeraldTheSeasonOfReturn.ActAsync( self.Target( land ) ), user => {
			user.NextDecision.HasPrompt( SpiritPrompt ).Choose( other.SpiritName );
			user.NextDecision.HasPrompt( "Gather up to (2)" ).Choose( "Done" );
		} );

		land[other.Presence.Token].ShouldBe( otherPresence + 1 );
		land[self.Presence.Token].ShouldBe( selfPresence );
	}

	[Fact]
	public async Task TargetingYourself_ThePlayingSpiritAddsItsOwn() {
		var (gs, self, _) = TwoSpiritGame.New( null, new RiverSurges() );
		Space land = gs.Island.Boards[0][5].ScopeSpace;
		gs.Island.Boards[0][8].ScopeSpace.Init( self.Presence.Token, 1 );
		self.Presence.Destroyed.Count = 1;
		int presence = land[self.Presence.Token];

		await TwoSpiritGame.Play( self, () => SkiesHeraldTheSeasonOfReturn.ActAsync( self.Target( land ) ),
			user => user.NextDecision.HasPrompt( "Gather up to (2)" ).Choose( "Done" ) );

		land[self.Presence.Token].ShouldBe( presence + 1 );
	}

}
