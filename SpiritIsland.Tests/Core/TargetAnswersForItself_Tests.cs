using SpiritIsland.FeatherAndFlame;
using SpiritIsland.NatureIncarnate;

namespace SpiritIsland.Tests.Core;

/// <summary>
/// Powers that make the target spirit decide things: the target answers, and the target's hand, Energy and lands are used,
/// not the playing spirit's. (A solo game cannot show these, because the target is the playing spirit.)
/// </summary>
public class TargetAnswersForItself_Tests {

	/// <summary> The playing spirit (with the given elements) and a real target spirit with presence only on the hub (A5). </summary>
	static (GameState gs, Spirit self, Spirit target, Space hub) NewGame( string playerElements = "" ) {
		var self = new TestSpirit();
		var target = new RiverSurges();
		var (gs, _, _) = (TwoSpiritGame.New( target, self ));
		foreach( Space s in target.Presence.Lands.ToArray() )
			s.Init( target.Presence.Token, 0 );
		Space hub = gs.Island.Boards[0][5].ScopeSpace;
		hub.Init( target.Presence.Token, 3 );
		if( playerElements != "" )
			foreach( var (el, count) in ElementStrings.Parse( playerElements ) )
				self.Elements[el] = count;
		return (gs, self, target, hub);
	}

	[Fact]
	public async Task UnrelentingGrowth_TheTargetGainsThePowerCard_NotThePlayingSpirit() {
		var (_, self, target, hub) = NewGame( "3 sun,3 plant" );
		Space land = hub.Adjacent_Existing.First( s => !s.SpaceSpec.IsOcean );
		int selfHand = self.Hand.Count;
		int targetHand = target.Hand.Count;

		await TwoSpiritGame.Play( self, () => UnrelentingGrowth.ActAsync( self.Target( target ) ), user => {
			var targetUser = new VirtualUser( target );
			targetUser.NextDecision.HasPrompt( "Where would you like to place your presence?" ).Choose( land.SpaceSpec.Label );
			targetUser.NextDecision.HasPrompt( Prompts.SelectPresenceTo() ).ChooseFirst();
			targetUser.NextDecision.HasPrompt( Prompts.SelectPresenceTo() ).ChooseFirst();
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" ); // the playing spirit's threshold
			targetUser.SelectsMinorDeck();
			targetUser.SelectMinorPowerCard();
		} );

		target.Hand.Count.ShouldBe( targetHand + 1 );
		self.Hand.Count.ShouldBe( selfHand );
	}

	[Fact]
	public async Task MantleOfDread_TheTargetChoosesTheLandAndWhatIsPushed() {
		var (_, self, target, hub) = NewGame();
		hub.Given_HasTokens( "1E@1,1T@2" );
		Space destination = hub.Adjacent_Existing.First();

		await TwoSpiritGame.Play( self, () => MantleOfDread.ActAsync( self.Target( target ) ), user => {
			var targetUser = new VirtualUser( target );
			targetUser.NextDecision.HasPrompt( "Select land to push 1 exploer & 1 town from" ).Choose( hub.SpaceSpec.Label );
			targetUser.NextDecision.HasPrompt( "Push up to (2)" ).Choose( $"E@1 on {hub.SpaceSpec.Label} => {destination.SpaceSpec.Label}" );
			targetUser.NextDecision.HasPrompt( "Push up to (1)" ).Choose( $"T@2 on {hub.SpaceSpec.Label} => {destination.SpaceSpec.Label}" );
		} );

		hub.Sum( Human.Explorer ).ShouldBe( 0 );
		hub.Sum( Human.Town ).ShouldBe( 0 );
	}

	[Fact]
	public async Task SolidifyEchoes_TheTargetRegainsTheForgottenUniqueAndPaysForIt_NotThePlayingSpirit() {
		var (_, self, target, _) = NewGame( "2 sun,2 moon,2 earth" );
		target.Presence.Destroyed.Count = 0;
		target.Energy = 20;
		self.Energy = 20;
		PowerCard forgotten = target.Hand.First( c => 0 < c.Cost );
		target.Forget.ThisCard( forgotten );

		await TwoSpiritGame.Play( self, () => SolidifyEchoesOfMajestyPast.ActAsync( self.Target( target ) ), user => {
			user.NextDecision.HasPrompt( "Select Central Hub" ).ChooseFirst();
			var targetUser = new VirtualUser( target );
			user.NextDecision.HasPrompt( "Activate Element Threshold?" ).Choose( "Yes" );
			targetUser.NextDecision.HasPrompt( "Regain Unique" ).Choose( forgotten.Title );
			targetUser.NextDecision.HasPrompt( $"Pay {forgotten.Cost} to play {forgotten.Title}?" ).Choose( $"Yes, pay {forgotten.Cost} now." );
		} );

		target.InPlay.Select( c => c.Title ).ShouldContain( forgotten.Title );
		target.Energy.ShouldBe( 20 - forgotten.Cost );
		self.Energy.ShouldBe( 20 );
	}

	[Fact]
	public async Task TravelersBoon_TheTargetDoesTheMoving() {
		var self = new FinderOfPathsUnseen();
		var target = new RiverSurges();
		var (gs, _, _) = TwoSpiritGame.New( target, self );
		foreach( Space s in self.Presence.Lands.Concat( target.Presence.Lands ).ToArray() ) {
			s.Init( self.Presence.Token, 0 );
			s.Init( target.Presence.Token, 0 );
		}
		Space selfLand = gs.Island.Boards[0][3].ScopeSpace;
		selfLand.Init( self.Presence.Token, 1 );
		Space from = gs.Island.Boards[1][4].ScopeSpace;
		from.Init( target.Presence.Token, 1 );
		from.Given_HasTokens( "1D@2,1E@1" );

		await TwoSpiritGame.Play( self, () => TravelersBoon.ActAsync( self.Target( target ) ), user => {
			var targetUser = new VirtualUser( target );
			targetUser.NextDecision.HasPrompt( "Move up to 3 of your presence to:" ).Choose( selfLand.SpaceSpec.Label );
			targetUser.NextDecision.HasPrompt( "Move up to (1)" ).ChooseFirst();
			targetUser.NextDecision.HasPrompt( "Bring up to (2)" ).ChooseFirst();
			targetUser.NextDecision.HasPrompt( "Bring up to (1)" ).ChooseFirst();
		} );

		selfLand[target.Presence.Token].ShouldBe( 1 );
		from[target.Presence.Token].ShouldBe( 0 );
		from.Sum( Human.Dahan ).ShouldBe( 0 ); // the target brought them along
	}
}
