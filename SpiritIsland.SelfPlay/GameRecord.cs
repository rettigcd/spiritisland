using System.Globalization;
using System.Text;

namespace SpiritIsland.SelfPlay;

/// <summary> What to play: one cell of the setup matrix. </summary>
public record Setup( string Spirit, string Board, string? Adversary, int Level ) {
	public string Label => $"{Spirit} / {Board} / {(Adversary is null ? "no adversary" : $"{Adversary} {Level}")}";
}

/// <summary> One game, as one CSV row. Result is Victory, Defeat, Error or Timeout. </summary>
public record GameRecord(
	Setup Setup, string Policy, int GameSeed, int AgentSeed,
	string Result, string Cause,
	int Difficulty, int Score, int InvaderCardsInDeck, int InvaderCardsOut, int Dahan, int Blight,
	int FearCardsEarned, int FearInPool, int TerrorLevel,
	int Rounds, int Decisions, int OptionsOffered, long Ms,
	string? Error,
	int Searched = 0, int Mattered = 0, double MeanSpread = 0,
	double Powers = 0, double PowerCards = 0, double PowerTiers = 0, string PowersByRound = "", string EnergyByRound = ""
) {
	public bool Won => Result == "Victory";
	public bool Finished => Result is "Victory" or "Defeat";

	public static readonly string Header = string.Join( ",",
		"gameSeed", "agentSeed", "policy", "spirit", "board", "adversary", "level", "difficulty",
		"result", "cause", "score", "invaderCardsInDeck", "invaderCardsOut", "dahan", "blight",
		"fearCardsEarned", "fearInPool", "terrorLevel", "rounds", "decisions", "optionsOffered", "ms", "error",
		"searched", "mattered", "meanSpread", "powers", "powerCards", "powerTiers", "powersByRound", "energyByRound" );

	public string ToCsv() => string.Join( ",",
		I( GameSeed ), I( AgentSeed ), Q( Policy ), Q( Setup.Spirit ), Q( Setup.Board ), Q( Setup.Adversary ?? "" ), I( Setup.Level ), I( Difficulty ),
		Q( Result ), Q( Cause ), I( Score ), I( InvaderCardsInDeck ), I( InvaderCardsOut ), I( Dahan ), I( Blight ),
		I( FearCardsEarned ), I( FearInPool ), I( TerrorLevel ), I( Rounds ), I( Decisions ), I( OptionsOffered ), I( Ms ), Q( Error ?? "" ),
		I( Searched ), I( Mattered ), D( MeanSpread ), D( Powers ), D( PowerCards ), D( PowerTiers ), Q( PowersByRound ), Q( EnergyByRound ) );

	static string D( double d ) => d.ToString( "0.###", CultureInfo.InvariantCulture );

	static string I( long n ) => n.ToString( CultureInfo.InvariantCulture );

	/// <summary> CSV field: quoted when needed; newlines flattened so one game is always one line. </summary>
	static string Q( string s ) {
		s = s.Replace( "\r", "" ).Replace( '\n', ' ' );
		if( s.IndexOfAny( [',', '"'] ) < 0 ) return s;
		return new StringBuilder( "\"" ).Append( s.Replace( "\"", "\"\"" ) ).Append( '"' ).ToString();
	}
}
