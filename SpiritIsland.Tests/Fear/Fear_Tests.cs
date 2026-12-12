namespace SpiritIsland.Tests.Fear;

public class Fear_Tests {

	readonly GameState _gs;

	public Fear_Tests() {
		_gs = new SoloGameState();
		_fearCard = _gs.WatchForFearCard();
	}
	readonly Task<Log.FearCardRevealed> _fearCard;

	[Fact]
	public async Task TriggerDirect() {
		Given_EnoughFearToTriggerCard();
		await _gs.Fear.ResolveActivatedCards(); // When
		Assert_PresentsFearToUser();
	}

	[Fact]
	public async Task TriggerAsPartofInvaderActions() {
		Given_EnoughFearToTriggerCard();
		await InvaderPhase.ActAsync( _gs ); // When
		Assert_PresentsFearToUser();
	}

	[Fact]
	public void GetName() {
		new AvoidTheDahan().Text.ShouldBe( "Avoid the Dahan" );
	}

	[Fact]
	public async Task FearCard_EarningTheLastFearCard_WinsBeforeTheNextCardResolves() {
		_gs.AddStandardWinLossChecks();
		_gs.Island.Boards[0][5].Given_HasTokens( "1C@3" );        // not a Terror Level 1-3 win
		_gs.Fear.Add( 8 * 4 );                                // 8 cards earned, 1 left in the deck
		_gs.Fear.ActivatedCards.Push( new EarnsAFearCard() ); // resolves first and earns the last one

		GameOverException ex = await Should.ThrowAsync<GameOverException>( () => InvaderPhase.ActAsync( _gs ) );

		ex.Status.Result.ShouldBe( GameOverResult.Victory );
		_gs.Fear.ActivatedCards.Count.ShouldBe( 9 ); // the 8 plus the last one earned: won without resolving any at Terror Level 4
	}

	class EarnsAFearCard : FearCardBase, IFearCard {
		string IOption.Text => "Earns a fear card";
		[FearLevel( "x" )] public override Task Level1( GameState gs ) { gs.Fear.Add( gs.Fear.PoolMax ); return Task.CompletedTask; }
		[FearLevel( "x" )] public override Task Level2( GameState gs ) => Level1( gs );
		[FearLevel( "x" )] public override Task Level3( GameState gs ) => Level1( gs );
	}

	void Given_EnoughFearToTriggerCard() {
		_gs.Fear.Add( 4 );
	}

	async void Assert_PresentsFearToUser() {
		(await _fearCard).Msg().Equals("Null Fear Card : 1 : x");
	}

}
