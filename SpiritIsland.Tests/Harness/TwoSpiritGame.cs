#nullable enable
namespace SpiritIsland.Tests;

/// <summary>
/// Helpers for testing powers that involve two spirits: a game of two spirits on two boards, and playing a power
/// as one spirit while the other answers.
/// </summary>
static class TwoSpiritGame {

	/// <summary> A game of 2 spirits on 2 boards, with Minor and Major decks. </summary>
	/// <param name="target"> The second spirit (a TestSpirit if not given). </param>
	/// <param name="self"> The first spirit, the one that plays powers (a TestSpirit if not given). </param>
	public static (GameState gs, Spirit self, Spirit target) New( Spirit? target = null, Spirit? self = null ) {
		self ??= new TestSpirit();
		target ??= new TestSpirit();
		var layout = GameBuilder.TwoBoardLayout;
		Board[] boards = [BoardFactory.Build( "A", layout[0] ), BoardFactory.Build( "B", layout[1] )];
		var gs = new GameState( [self, target], boards, 0 ) {
			MinorCards = new PowerCardDeck( typeof( RiversBounty ).ScanForMinors(), 1, PowerType.Minor, 2 ), // a pile for each spirit
			MajorCards = new PowerCardDeck( typeof( RiversBounty ).ScanForMajors(), 1, PowerType.Major, 2 ),
		};
		gs.Initialize();
		return (gs, self, target);
	}

	/// <summary> Plays a power as the spirit (in its own action scope); the scripted answers are the spirit's. </summary>
	public static async Task Play( Spirit self, Func<Task> power, Action<VirtualUser>? userActions = null, Spirit? answers = null ) {
		Task play = Task.Run( async () => {
			await using ActionScope scope = await ActionScope.StartSpiritAction( ActionCategory.Spirit_Power, self );
			await power();
		} );
		userActions?.Invoke( new VirtualUser( answers ?? self ) ); // (answers: the spirit that is asked, when it is not the one playing)
		await play.ShouldComplete( "power" );
	}

}
