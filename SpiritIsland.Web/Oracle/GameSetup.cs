using SpiritIsland.Web.View;

namespace SpiritIsland.Web.Oracle;

/// <summary> What may be chosen when starting a game. </summary>
/// <param name="Seed">Null picks a random one.</param>
/// <param name="Aspects">The spirit's aspects to play with (see <see cref="SetupOptions.Aspects"/>); none if null.</param>
public record NewGameRequest( string Spirit, string Board, int? Seed = null, string? Adversary = null, int AdversaryLevel = 0, bool CommandTheBeasts = false, string[]? Aspects = null );

/// <summary> The expansions available, and the setup choices they expose. </summary>
public static class GameSetup {

	public static readonly GameBuilder Builder = new(
		new Basegame.GameComponentProvider(),
		new BranchAndClaw.GameComponentProvider(),
		new FeatherAndFlame.GameComponentProvider(),
		new JaggedEarth.GameComponentProvider(),
		new NatureIncarnate.GameComponentProvider(),
		new Horizons.GameComponentProvider()
	);

	public static string[] Spirits => Builder.SpiritNames;
	/// <summary> The engine builds G and H (Horizons' boards) too, but its own list of boards to choose from stops at F, so they are added here. </summary>
	public static string[] Boards => [.. BoardFactory.AvailableBoards, "G", "H"];

	public static Dictionary<string, int[]> Adversaries => Builder.AdversaryNames.ToDictionary(
		name => name,
		name => Builder.GetAdversaryBuilder( name ).Levels.Select( l => l.Level ).ToArray()
	);

	/// <summary> Each adversary's loss condition and levels, for choosing one. </summary>
	public static Dictionary<string, AdversaryInfoView> AdversaryInfo => Builder.AdversaryNames.ToDictionary(
		name => name,
		name => {
			IAdversaryBuilder adversary = Builder.GetAdversaryBuilder( name );
			return new AdversaryInfoView( adversary.LossCondition?.Description, [.. adversary.Levels.Select( LevelOf )] );
		} );

	public static AdversaryLevelView LevelOf( AdversaryLevel level ) => new( level.Level, level.Difficulty, level.Title, level.Description, level.FearCards );

	/// <summary> The aspects each spirit can take (only spirits that have some). </summary>
	public static Dictionary<string, string[]> Aspects => Builder.AspectNames
		.GroupBy( a => a.Spirit )
		.ToDictionary( g => g.Key, g => g.Select( a => a.Aspect ).Distinct().Order().ToArray() );

	/// <summary> For each spirit with aspects that clash: each such aspect, with the ones it cannot be taken with (they replace the same thing). </summary>
	public static Dictionary<string, Dictionary<string, string[]>> AspectConflicts => Aspects
		.Select( s => (Spirit: s.Key, Clashes: s.Value
			.Select( a => (Aspect: a, Others: s.Value.Where( b => a != b && Clash( s.Key, a, b ) ).ToArray()) )
			.Where( x => x.Others.Length > 0 )
			.ToDictionary( x => x.Aspect, x => x.Others )) )
		.Where( x => x.Clashes.Count > 0 )
		.ToDictionary( x => x.Spirit, x => x.Clashes );

	public static bool Clash( string spirit, string aspect, string other )
		=> Builder.AspectFor( new( spirit, aspect ) ).Replaces.Intersect( Builder.AspectFor( new( spirit, other ) ).Replaces ).Any();

	/// <exception cref="ArgumentException">the request names something that doesn't exist</exception>
	public static GameConfiguration Configure( NewGameRequest req ) {
		if( !Spirits.Contains( req.Spirit ) )
			throw new ArgumentException( $"Unknown spirit '{req.Spirit}'. Options: {string.Join( ", ", Spirits )}" );
		if( !Boards.Contains( req.Board ) )
			throw new ArgumentException( $"Unknown board '{req.Board}'. Options: {string.Join( ", ", Boards )}" );

		var cfg = new GameConfiguration { ShuffleNumber = req.Seed ?? Random.Shared.Next() }
			.ConfigSpirits( req.Spirit )
			.ConfigBoards( req.Board )
			.ConfigCommandBeasts( req.CommandTheBeasts );

		string[] aspects = [.. (req.Aspects ?? []).Distinct()];
		if( aspects.Length > 0 ) {
			string[] available = Aspects.GetValueOrDefault( req.Spirit ) ?? [];
			foreach( string aspect in aspects )
				if( !available.Contains( aspect ) )
					throw new ArgumentException( $"{req.Spirit} has no aspect '{aspect}'. Options: {string.Join( ", ", available )}" );
			for( int i = 0; i < aspects.Length; ++i )
				for( int j = i + 1; j < aspects.Length; ++j )
					if( Clash( req.Spirit, aspects[i], aspects[j] ) )
						throw new ArgumentException( $"{aspects[i]} and {aspects[j]} cannot be taken together." );
			cfg.ConfigAspects( [.. aspects.Select( a => new AspectConfigKey( req.Spirit, a ) )] );
		}

		if( !string.IsNullOrEmpty( req.Adversary ) ) {
			if( !Adversaries.TryGetValue( req.Adversary, out int[]? levels ) )
				throw new ArgumentException( $"Unknown adversary '{req.Adversary}'. Options: {string.Join( ", ", Adversaries.Keys )}" );
			if( !levels.Contains( req.AdversaryLevel ) )
				throw new ArgumentException( $"Adversary level must be one of: {string.Join( ", ", levels )}" );
			cfg.ConfigAdversary( req.Adversary, req.AdversaryLevel );
		}
		return cfg;
	}
}
