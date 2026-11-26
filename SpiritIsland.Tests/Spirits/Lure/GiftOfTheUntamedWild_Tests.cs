namespace SpiritIsland.Tests.Spirits.LureNS;

/// <summary>
/// Gift of the Untamed Wild (Lure): "Target Spirit chooses to either: add 1 Wilds to one of their lands. -or- Replace 1
/// of their Presence with 1 Disease." Slow, targets any spirit (solo, the target is the playing spirit).
/// </summary>
public class GiftOfTheUntamedWild_Tests {

	const string WildsOption = "Add 1 wilds to one of your lands";
	const string DiseaseOption = "Replace 1 of your presence with 1 disease";

	/// <summary> A spirit with 2 presence on the hub and 1 on another land. </summary>
	static (SoloGameState gs, Spirit spirit, Space hub, Space other) NewGame() {
		var spirit = new RiverSurges();
		var gs = new SoloGameState( spirit, Boards.A );
		gs.Initialize();
		foreach( Space s in spirit.Presence.Lands.ToArray() )
			s.Init( spirit.Presence.Token, 0 );
		Space hub = gs.Board[5].ScopeSpace;
		hub.Init( spirit.Presence.Token, 2 );
		Space other = gs.Board[8].ScopeSpace;
		other.Init( spirit.Presence.Token, 1 );
		return (gs, spirit, hub, other);
	}

	[Fact]
	public async Task TheTarget_MayAdd1WildsToOneOfItsLands() {
		var (_, spirit, hub, _) = NewGame();
		int wilds = hub.Wilds.Count;

		await TwoSpiritGame.Play( spirit, () => GiftOfTheUntamedWild.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( "Select action" ).HasOptions( $"{WildsOption},{DiseaseOption}" ).Choose( WildsOption );
			user.NextDecision.HasPrompt( "Add 1 Wilds" ).Choose( hub.SpaceSpec.Label );
		} );

		hub.Wilds.Count.ShouldBe( wilds + 1 );
	}

	[Fact]
	public async Task TheTarget_MayReplace1PresenceWith1Disease() {
		var (_, spirit, hub, _) = NewGame();
		int disease = hub.Disease.Count;

		await TwoSpiritGame.Play( spirit, () => GiftOfTheUntamedWild.ActAsync( spirit.Target( spirit ) ), user => {
			user.NextDecision.HasPrompt( "Select action" ).Choose( DiseaseOption );
			user.NextDecision.HasPrompt( "Replace Presence with 1 disease" ).Choose( $"{( (IOption)spirit.Presence.Token ).Text} on {hub.SpaceSpec.Label}" );
		} );

		hub[spirit.Presence.Token].ShouldBe( 1 );
		hub.Disease.Count.ShouldBe( disease + 1 );
	}


}
