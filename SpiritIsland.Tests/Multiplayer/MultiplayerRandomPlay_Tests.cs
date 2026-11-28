using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;
using Xunit.Abstractions;

namespace SpiritIsland.Tests.Multiplayer;

/// <summary>
/// Games of 2 and 3 spirits played with random picks (as <c>EverySpirit_Tests</c> does for one spirit), to flush out anything that assumes a
/// single spirit. Which spirit acts next, what it picks, and who answers the questions that other spirits' actions leave, are all random.
/// After each action the game must be in a step that its menu fits, the version must not go down, nobody may be stuck, and (every few actions)
/// a save loaded onto a freshly built game must be the same game. A failure says the spirits and the seed, to play it again.
/// </summary>
public class MultiplayerRandomPlay_Tests( ITestOutputHelper output ) {

	static readonly GameBuilder Builder = new(
		new Basegame.GameComponentProvider(),
		new BranchAndClaw.GameComponentProvider(),
		new FeatherAndFlame.GameComponentProvider(),
		new JaggedEarth.GameComponentProvider(),
		new NatureIncarnate.GameComponentProvider(),
		new Horizons.GameComponentProvider() );

	const int Seeds = 25;
	const int MaxActions = 250;
	const int ReloadEvery = 10;

	public static IEnumerable<object[]> Games => from count in new[] { 2, 3 } from seed in Enumerable.Range( 0, Seeds ) select new object[] { count, seed };

	static GameConfiguration Config( string[] spirits, int seed )
		=> new GameConfiguration { ShuffleNumber = seed + 1 }.ConfigSpirits( spirits ).ConfigBoards( [.. new[] { "A", "B", "C" }.Take( spirits.Length )] );

	static string[] ChooseSpirits( int count, int seed ) {
		var rng = new Random( seed * 7919 + count );
		return [.. Builder.SpiritNames.OrderBy( _ => rng.Next() ).Take( count )];
	}

	/// <summary> The menu kind that goes with each step (nobody may be offered Fast while another is still in Growth, and so on). </summary>
	static void CheckTheMenuFitsTheStep( MultiplayerGame game, int seat, PendingMenu menu ) {
		SyncStep step = game.Step;
		bool fits = menu.Kind switch {
			MenuKind.Init => step == SyncStep.Init,
			MenuKind.Growth or MenuKind.PlayCards => step == SyncStep.Growth,
			MenuKind.Fast => step == SyncStep.Fast,
			MenuKind.Slow => step == SyncStep.Slow,
			MenuKind.Invaders => step == SyncStep.Invaders && seat == Lockstep.InvaderSeat,
			MenuKind.TimePasses => step == SyncStep.TimePasses,
			_ => true, // Waiting, GameOver, Suspended
		};
		fits.ShouldBeTrue( $"seat {seat} was offered a {menu.Kind} menu while the game is in {step}" );
	}

	static async Task<JsonObject> Save( MultiplayerGame game ) => await Task.Run( () => {
		ActionScope.Initialize( game.GameState.RootScope );
		return game.Save();
	} );

	/// <summary> The game, saved and loaded onto a freshly built one, must save as the same game. </summary>
	static async Task CheckASaveLoadsAsTheSameGame( GameConfiguration cfg, MultiplayerGame game ) {
		JsonObject save = await Save( game );
		JsonObject file = MultiplayerGameFile.ToJson( cfg, save.DeepClone().AsObject() );
		JsonObject throughText = JsonNode.Parse( file.ToJsonString() )!.AsObject();
		MultiplayerGame loaded = await Task.Run( () => MultiplayerGameFile.FromJson( throughText, Builder ).Game );
		JsonObject again = await Save( loaded );
		SoloParity_Tests.FirstDifference( save.ToJsonString(), again.ToJsonString() ).ShouldBe( "(no difference by path)", "a save loaded onto a fresh game is not the same game" );
	}

	/// <summary> Takes the menu choice, answering the decisions that the spirit itself is asked as it goes. </summary>
	static async Task<PendingMenu> Choose( MultiplayerGame game, Spirit spirit, int index, Func<IDecision, IOption> pick ) {
		Task<PendingMenu> call = game.ChooseAsync( spirit, index );
		var waited = System.Diagnostics.Stopwatch.StartNew();
		while( !call.IsCompleted ) {
			if( 20 < waited.Elapsed.TotalSeconds ) throw new TimeoutException( $"{spirit.SpiritName} is stuck: it waits for a decision that nobody makes" );
			if( !spirit.Portal.WaitForNext( 10 ) ) continue;
			IDecision decision = spirit.Portal.Next!;
			spirit.Portal.Choose( decision, pick( decision ) );
		}
		return await call;
	}

	[Theory]
	[MemberData( nameof( Games ) )]
	public async Task GamesOfSeveralSpirits_PlayedWithRandomPicks_NeverBreakTheRules( int spiritCount, int seed ) {
		string[] names = ChooseSpirits( spiritCount, seed );
		GameConfiguration cfg = Config( names, seed );
		var rng = new Random( seed * 104729 + spiritCount );
		MultiplayerGame game = new( Builder.BuildGame( cfg ) );
		int lastVersion = 0, actions = 0, answers = 0, idle = 0;
		string last = "(start)";
		try {
			for( ; actions < MaxActions && game.Result is null; ++actions ) {
				// who acts: a spirit with a question to answer, or one that can take a menu choice
				var actors = new List<(Spirit spirit, bool answers)>();
				foreach( Spirit spirit in game.Spirits ) {
					if( 0 < game.QuestionsFor( spirit ).Length ) actors.Add( (spirit, true) );
					if( game.Lockstep.CanAct( Array.IndexOf( game.Spirits, spirit ) ) ) actors.Add( (spirit, false) );
				}
				if( actors.Count == 0 ) throw new InvalidOperationException( $"nobody can act in {game.Step} and nobody has a question" );
				var (actor, answering) = actors[rng.Next( actors.Count )];
				int seat = Array.IndexOf( game.Spirits, actor );

				if( answering ) {
					PendingQuestion[] questions = game.QuestionsFor( actor );
					PendingQuestion question = questions[rng.Next( questions.Length )];
					last = $"{actor.SpiritName} answers '{question.Prompt}'";
					await game.AnswerAsync( actor, question.Id, rng.Next( question.Options.Length ) );
					++answers;
					idle = 0;
				}
				else {
					PendingMenu menu = await game.AdvanceAsync( actor );
					CheckTheMenuFitsTheStep( game, seat, menu );
					if( menu.Kind == MenuKind.GameOver ) break;
					if( menu.Kind == MenuKind.Waiting ) {
						if( 40 < ++idle ) throw new InvalidOperationException( $"everybody is waiting: step {game.Step}, waiting on {string.Join( ",", menu.WaitingOn ?? [] )}" );
						continue;
					}
					idle = 0;
					bool canBeDone = menu.Kind is MenuKind.Fast or MenuKind.Slow;
					int index = menu.Options.Length == 0 ? 0 : canBeDone && rng.Next( 4 ) == 0 ? MultiplayerGame.Done : rng.Next( menu.Options.Length );
					last = $"{actor.SpiritName} takes {menu.Kind} menu choice {( index == MultiplayerGame.Done ? "Done" : menu.Options.Length == 0 ? "-" : menu.Options[index].Title )}";
					await Choose( game, actor, index, d => d.Options[rng.Next( d.Options.Length )] );
				}
				game.Version.ShouldBeGreaterThanOrEqualTo( lastVersion, "the version went down" );
				lastVersion = game.Version;
				if( actions % ReloadEvery == 0 )
					await CheckASaveLoadsAsTheSameGame( cfg, game );
			}
			await CheckASaveLoadsAsTheSameGame( cfg, game );
		}
		catch( Exception ex ) when( ex is not Shouldly.ShouldAssertException ) {
			throw new InvalidOperationException( $"{string.Join( " + ", names )}, seed {seed}, after {actions} actions (round {game.GameState.RoundNumber}, {game.Step}); the last: {last}: {ex.Message}", ex );
		}
		catch( Shouldly.ShouldAssertException ex ) {
			throw new InvalidOperationException( $"{string.Join( " + ", names )}, seed {seed}, after {actions} actions (round {game.GameState.RoundNumber}, {game.Step}); the last: {last}: {ex.Message}", ex );
		}
		output.WriteLine( $"{string.Join( " + ", names )}, seed {seed}: {actions} actions, {answers} answered questions, round {game.GameState.RoundNumber}, {( game.Result is null ? "not over" : "over: " + game.Result )}" );
	}

	/// <summary>
	/// A game played to the end: every spirit does the least it can (takes the first Growth choice, plays no cards, ends Fast and Slow, answers
	/// with the first option or "Done"), so the Invaders win. It goes through every step of every round for 2 and 3 spirits.
	/// </summary>
	[Theory]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public async Task AGamePlayedToTheEnd_ByDoingTheLeast( int spiritCount ) {
		string[] names = [VitalStrength.Name, RiverSurges.Name, Basegame.Thunderspeaker.Name];
		GameConfiguration cfg = Config( [.. names.Take( spiritCount )], 3 );
		MultiplayerGame game = new( Builder.BuildGame( cfg ) );
		IOption Least( IDecision d ) => d.Options.FirstOrDefault( o => o.Text == "Done" ) ?? d.Options[0];
		int iterations = 0, rounds = 0;

		while( game.Result is null && iterations++ < 6000 ) {
			foreach( Spirit spirit in game.Spirits ) {
				foreach( PendingQuestion question in game.QuestionsFor( spirit ) ) {
					int done = Array.IndexOf( question.Options, "Done" );
					await game.AnswerAsync( spirit, question.Id, 0 <= done ? done : 0 );
				}
				PendingMenu menu = await game.AdvanceAsync( spirit );
				CheckTheMenuFitsTheStep( game, Array.IndexOf( game.Spirits, spirit ), menu );
				if( menu.Kind is MenuKind.Waiting or MenuKind.GameOver ) continue;
				int index = menu.Kind is MenuKind.Fast or MenuKind.Slow ? MultiplayerGame.Done : 0;
				await Choose( game, spirit, index, Least );
			}
			rounds = Math.Max( rounds, game.GameState.RoundNumber );
		}

		game.Result.ShouldNotBeNull( $"the game was not over after {iterations} turns of the spirits (round {rounds})" );
		foreach( Spirit spirit in game.Spirits )
			( await game.AdvanceAsync( spirit ) ).Kind.ShouldBe( MenuKind.GameOver ); // a game that is over is over for everyone
		output.WriteLine( $"{spiritCount} spirits: over in round {rounds}: {game.Result}" );
	}
}
