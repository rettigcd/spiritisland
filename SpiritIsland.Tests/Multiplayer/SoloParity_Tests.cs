using SpiritIsland.Multiplayer;
using SpiritIsland.SinglePlayer;
using Xunit.Abstractions;

namespace SpiritIsland.Tests.Multiplayer;

/// <summary>
/// A multiplayer game with one spirit must give the same experience as SoloGame. Each spirit plays a seeded game of random picks through
/// SoloGame (AdvanceAsync/ChooseAsync), recording the menus, the prompts it is asked, its picks and the whole game state after every
/// action. The same picks are then replayed through MultiplayerGame with the one spirit, and every menu, prompt and state must match.
/// The replay is also done with the game saved and loaded onto a freshly built game after every action.
/// </summary>
public class SoloParity_Tests( ITestOutputHelper output ) {

	const int MaxActions = 400;

	/// <summary> Every spirit, with a few different games each (random picks end a game after a few rounds, so one game covers little). </summary>
	public static IEnumerable<object[]> Spirits => TestGames.GameBuilder.SpiritNames
		.SelectMany( name => Enumerable.Range( 0, GamesPerSpirit ).Select( game => new object[] { name, game } ) );

	const int GamesPerSpirit = 4;

	/// <summary> What the two engines have in common for this test: the stepwise calls. </summary>
	interface IStepper {
		Spirit Spirit { get; }
		GameState GameState { get; }
		Task<PendingMenu> AdvanceAsync();
		Task<PendingMenu> ChooseAsync( int index );

		/// <summary> Saves the game and carries on with a freshly built game with the save loaded. False when it does nothing (the first engine). </summary>
		Task<bool> ReloadAsync();
	}

	class SoloStepper( SoloGame game ) : IStepper {
		public Spirit Spirit => game.Spirit;
		public GameState GameState => game.GameState;
		public Task<PendingMenu> AdvanceAsync() => game.AdvanceAsync();
		public Task<PendingMenu> ChooseAsync( int index ) => game.ChooseAsync( index );
		public Task<bool> ReloadAsync() => Task.FromResult( false );
	}

	class MultiplayerStepper( MultiplayerGame first, GameConfiguration config, bool reload ) : IStepper {
		MultiplayerGame _game = first;
		public Spirit Spirit => _game.Spirits[0];
		public GameState GameState => _game.GameState;
		public Task<PendingMenu> AdvanceAsync() => _game.AdvanceAsync( Spirit );
		public Task<PendingMenu> ChooseAsync( int index ) => _game.ChooseAsync( Spirit, index );

		public Task<bool> ReloadAsync() {
			if( !reload ) return Task.FromResult( false );
			// as if the process had restarted: through the text of the save, onto a game built from the configuration
			JsonObject file = MultiplayerGameFile.ToJson( config, _game.Save() );
			_game = MultiplayerGameFile.FromJson( JsonNode.Parse( file.ToJsonString() )!.AsObject(), TestGames.GameBuilder ).Game;
			return Task.FromResult( true );
		}
	}

	/// <summary> The picks of the first game, or the picks to play back. </summary>
	class Script( Random? random ) {

		/// <summary> A pick by position, for a menu: its order has to be the same in both games. </summary>
		public int Pick( string what, int count ) => Pick( what, count, null );

		/// <summary>
		/// A pick by text, for a prompt: the order of a prompt's options is not stable across a save and a load (presence is listed in hash
		/// order), so the same option is found again by what it says. <paramref name="what"/> must not depend on the order.
		/// </summary>
		public int PickByText( string what, string[] options ) => Pick( what, options.Length, options );

		int Pick( string what, int count, string[]? options ) {
			if( random is not null ) {
				int pick = random.Next( count );
				_entries.Add( (what, pick, options?[pick]) );
				return pick;
			}
			if( _position >= _entries.Count )
				throw new InvalidOperationException( $"The replay went past the {_entries.Count} recorded picks, at: {what}" );
			var (recorded, index, text) = _entries[_position++];
			if( recorded != what )
				throw new InvalidOperationException( $"Pick {_position} differs.\nrecorded: {recorded}\nreplayed: {what}" );
			if( options is null )
				return index;
			int found = Array.IndexOf( options, text );
			return 0 <= found ? found : throw new InvalidOperationException( $"Pick {_position}: '{text}' is not among the options of: {what}" );
		}

		public Script Replay() {
			var replay = new Script( null );
			replay._entries.AddRange( _entries );
			return replay;
		}

		readonly List<(string what, int pick, string? text)> _entries = [];
		int _position;
	}

	/// <summary> Everything one game did: a line for each menu, prompt and state, in order. </summary>
	record Trace( List<string> Lines, List<string?> States );

	static string State( GameState gs ) => gs.ToJson( new GameStateSerializationContext( gs ) ).ToJsonString();

	static string Describe( PendingMenu menu ) => $"menu {menu.Kind}: {string.Join( " | ", menu.Options.Select( o => o.Title ) )}";

	/// <summary>
	/// Plays until the game ends or <see cref="MaxActions"/> menus have been resolved, answering every prompt through the script. An
	/// exception from the engine ends the game too (random picks reach engine bugs): it is part of the trace, so both engines have to fail
	/// the same way at the same point.
	/// </summary>
	static async Task<Trace> Play( IStepper game, Script script ) {
		var trace = new Trace( [], [] );
		try { return await PlayCore( game, script, trace ); }
		catch( InvalidOperationException ex ) { // (a replay that cannot follow the recorded picks ends the trace, so the game states before it are compared first)
			trace.Lines.Add( "replay stopped: " + ex.Message );
			trace.States.Add( null );
			return trace;
		}
	}
	static async Task<Trace> PlayCore( IStepper game, Script script, Trace trace ) {
		void Add( string line, string? state = null ) { trace.Lines.Add( line ); trace.States.Add( state ); }

		PendingMenu menu = await game.AdvanceAsync();
		for( int action = 0; action < MaxActions; ++action ) {
			Add( Describe( menu ), State( game.GameState ) );
			if( menu.Kind is MenuKind.GameOver or MenuKind.Suspended )
				break;

			// Fast and Slow can also be ended (Done); that is picked about 1 time in 4, so that the game goes on for a while.
			bool canBeDone = menu.Kind is MenuKind.Fast or MenuKind.Slow;
			int options = Math.Max( 1, menu.Options.Length );
			int pick = script.Pick( Describe( menu ), canBeDone ? options * 3 + 1 : options );
			int index = canBeDone ? ( pick == options * 3 ? SoloGame.Done : pick / 3 ) : ( menu.Options.Length == 0 ? 0 : pick );
			Add( $"choose {index}" );

			Task<PendingMenu> chosen = game.ChooseAsync( index );
			var waited = System.Diagnostics.Stopwatch.StartNew();
			while( !chosen.IsCompleted ) {
				if( 15 < waited.Elapsed.TotalSeconds ) // (a game that is stuck would hang the whole run)
					throw new TimeoutException( $"stuck for 15 seconds after: {Describe( menu )}, choose {index}" );
				if( !game.Spirit.Portal.WaitForNext( 20 ) ) continue;
				IDecision decision = game.Spirit.Portal.Next!;
				string[] texts = [.. decision.Options.Select( o => o.Text )];
				string what = $"prompt {decision.Prompt}: {string.Join( ",", texts.Order( StringComparer.Ordinal ) )}";
				int option = script.PickByText( what, texts );
				Add( what + $" -> {texts[option]}" );
				game.Spirit.Portal.Choose( decision, decision.Options[option] );
			}
			try {
				menu = await chosen;
				if( menu.Kind != MenuKind.GameOver && await game.ReloadAsync() ) // (a game that is over is not saved as over)
					menu = await game.AdvanceAsync(); // the reloaded game gives the same menu back
			}
			catch( Exception ex ) {
				Add( $"exception {ex.GetType().Name}: {ex.Message}" );
				break;
			}
		}
		return trace;
	}

	static GameConfiguration Config( string spirit, int seed ) => new GameConfiguration { ShuffleNumber = seed }.ConfigSpirits( spirit ).ConfigBoards( "A" );

	/// <summary> Where two game states first differ: the path to it and the two values. Objects are compared by key, so their order does not matter. </summary>
	internal static string FirstDifference( string expected, string actual ) => Diff( "", JsonNode.Parse( expected ), JsonNode.Parse( actual ) ) ?? "(no difference by path)";

	static string? Diff( string path, JsonNode? a, JsonNode? b ) {
		if( a is JsonObject ao && b is JsonObject bo ) {
			// A space with no tokens that only one side has (a space is created when first looked at) is the same as none.
			static bool IsEmptySpace( JsonNode? n ) => n is JsonObject { Count: 2 } o && o["Tokens"] is JsonObject { Count: 0 };
			foreach( var (key, value) in ao ) {
				if( !bo.ContainsKey( key ) && IsEmptySpace( value ) ) continue;
				if( !bo.ContainsKey( key ) ) return $"{path}/{key}: only in solo ({Clip( value?.ToJsonString() ?? "null" )})";
				string? d = Diff( $"{path}/{key}", value, bo[key] );
				if( d is not null ) return d;
			}
			foreach( var (key, value) in bo )
				if( !ao.ContainsKey( key ) && !IsEmptySpace( value ) ) return $"{path}/{key}: only in multiplayer ({Clip( value?.ToJsonString() ?? "null" )})";
			return null;
		}
		if( a is JsonArray aa && b is JsonArray ba ) {
			// A list of [name, count] pairs (Elements, prepared elements) is a set: its order is not kept when entries are removed and added.
			static bool IsCounts( JsonArray x ) => 0 < x.Count && x.All( n => n is JsonArray { Count: 2 } p && p[0] is JsonValue v && v.TryGetValue<string>( out _ ) && p[1] is JsonValue c && c.TryGetValue<int>( out _ ) );
			static JsonArray Sorted( JsonArray x ) => new( x.OrderBy( n => n![0]!.GetValue<string>(), StringComparer.Ordinal ).Select( n => JsonNode.Parse( n!.ToJsonString() ) ).ToArray() );
			if( IsCounts( aa ) && IsCounts( ba ) ) { aa = Sorted( aa ); ba = Sorted( ba ); }
			if( aa.Count != ba.Count ) return $"{path}: solo has {aa.Count} items, multiplayer {ba.Count}: {Clip( a.ToJsonString() )} vs {Clip( b.ToJsonString() )}";
			for( int i = 0; i < aa.Count; ++i ) {
				string? d = Diff( $"{path}[{i}]", aa[i], ba[i] );
				if( d is not null ) return d;
			}
			return null;
		}
		string av = a?.ToJsonString() ?? "null", bv = b?.ToJsonString() ?? "null";
		return av == bv ? null : $"{path}: solo {Clip( av )} but multiplayer {Clip( bv )}";
	}

	static string Clip( string s ) => s.Length <= 300 ? s : s[..300] + "...";

	[Theory]
	[MemberData( nameof( Spirits ) )]
	public Task OneSpirit_MultiplayerGame_PlaysTheSameGameAsSoloGame( string spirit, int game )
		=> PlaysTheSameGame( spirit, game, savedAndLoadedAfterEveryAction: false );

	/// <summary>
	/// The same, with the game saved and loaded onto a freshly built game after every action. It finds problems in the engine's save and
	/// restore that no other test reaches (it found: Back Against the Wall's and Aid from Lesser Spirits' hooks lost, the presence totals per
	/// turn, Many Minds' beast token duplicated, Volcano's range lost).
	/// </summary>
	[Theory]
	[MemberData( nameof( Spirits ) )]
	public Task OneSpirit_MultiplayerGame_SavedAndLoadedAfterEveryAction_PlaysTheSameGameAsSoloGame( string spirit, int game )
		=> PlaysTheSameGame( spirit, game, savedAndLoadedAfterEveryAction: true );

	async Task PlaysTheSameGame( string spirit, int game, bool savedAndLoadedAfterEveryAction ) {
		int seed = spirit.Sum( c => (int)c ) % 1000 + 1 + 1000 * game; // (not GetHashCode: it differs from run to run)
		var script = new Script( new Random( seed ) );

		Trace solo = await Task.Run( async () => {
			GameState gs = Config( spirit, seed ).BuildGame();
			var soloGame = new SoloGame( gs );
			ActionScope.Initialize( gs.RootScope );
			return await Play( new SoloStepper( soloGame ), script );
		} );

		Trace multi = await Task.Run( async () => {
			GameConfiguration config = Config( spirit, seed );
			GameState gs = config.BuildGame();
			var multiplayerGame = new MultiplayerGame( gs );
			ActionScope.Initialize( gs.RootScope );
			return await Play( new MultiplayerStepper( multiplayerGame, config, savedAndLoadedAfterEveryAction ), script.Replay() );
		} );

		string ended = solo.Lines.Last().StartsWith( "exception" ) ? solo.Lines.Last()[..Math.Min( 90, solo.Lines.Last().Length )] : solo.Lines.Last( l => l.StartsWith( "menu" ) ).Split( ':' )[0];
		output.WriteLine( $"{spirit} #{game}{( savedAndLoadedAfterEveryAction ? " (saved and loaded after every action)" : "" )}: {solo.Lines.Count( l => l.StartsWith( "choose" ) )} actions, {solo.Lines.Count( l => l.StartsWith( "prompt" ) )} prompts, ended at {ended}" );
		for( int i = 0; i < Math.Min( solo.Lines.Count, multi.Lines.Count ); ++i ) {
			solo.Lines[i].ShouldBe( multi.Lines[i], $"{spirit}: line {i}" );
			// (the same state can be written with its keys in another order after a load, so compare by structure, not by text)
			if( solo.States[i] is not null && FirstDifference( solo.States[i]!, multi.States[i]! ) is var difference && difference != "(no difference by path)" )
				Assert.Fail( $"{spirit}: the game state differs after line {i} ({solo.Lines[i]}): {difference}" );
		}
		multi.Lines.Count.ShouldBe( solo.Lines.Count, $"{spirit}: the two games had a different number of steps" );
	}
}
