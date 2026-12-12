using System.Text.RegularExpressions;
using SpiritIsland.Log;

namespace SpiritIsland.Web.View;

/// <summary>
/// Which of the engine's log entries a player is shown, and how they are grouped. The groups are the Maui log's, and the
/// MCP server's alerts use the same ones.
/// </summary>
public static class LogFilter {

	/// <summary> The line to show for an entry; null for one that is not shown. </summary>
	public static LogLineView? From( ILogEntry entry ) {
		if( entry is ExceptionEntry ) return null; // a failure is reported as an error
		// every prompt and what was picked: kept so a saved game can be read back afterwards (the client hides them unless asked)
		if( entry is DecisionLogEntry ) return new LogLineView( "choice", Clean( entry.Msg( Log.LogLevel.Info ) ) );
		// Pieces moving and being replaced are Debug detail to the engine, but players want them. The rest of the Debug detail is on the board.
		if( entry is TokenMovedArgs moved ) return moved.Count == 0 ? null : new LogLineView( "move", Clean( entry.Msg( Log.LogLevel.Info ) ), Move: MoveOf( moved ) );
		if( entry is TokenReplacedArgs replaced ) return replaced.RemovedCount == 0 ? null : new LogLineView( "move", Clean( entry.Msg( Log.LogLevel.Info ) ) );
		if( Log.LogLevel.Info < entry.Level ) return null;
		string text = Clean( entry.Msg( Log.LogLevel.Info ) );
		return new LogLineView( KindOf( entry ), text, Invader: InvaderOf( entry, text ), Notice: NoticeOf( entry ) );
	}

	/// <summary> What the players are stopped to read: a fear card coming up, the island being blighted, and Command the Beasts. </summary>
	static LogNoticeView? NoticeOf( ILogEntry entry ) => entry switch {
		// (the level that applies is known before the card is flipped; it goes in the title and the text is that level's alone)
		FearCardRevealed { Card: { ActivatedTerrorLevel: int level } card } => new( $"Fear card: {card.Text} (Terror Level {level})", Clean( card.GetDescription( level ) ), Fear: FearOf( card ) ),
		FearCardRevealed fear => new( $"Fear card: {fear.Card.Text}", Clean( fear.GetInstructions() ), Fear: FearOf( fear.Card ) ),
		IslandBlighted blighted => new( $"The island is blighted: {blighted.Card.Name}", Clean( blighted.Card.Immediately.Description ), Blight: BlightOf( blighted.Card ) ),
		CommandBeasts beasts => new( "Command the Beasts", Clean( $"{beasts.Title}: {beasts.Desciption}" ), CommandTheBeasts: beasts.Title == CommandBeasts.Stage3 ? 3 : 2 ),
		_ => null,
	};

	public static FearCardView FearOf( IFearCard card ) => new( card.Text, [.. Enumerable.Range( 1, 3 ).Select( level => Clean( card.GetDescription( level ) ) )], card.ActivatedTerrorLevel );

	public static BlightCardView BlightOf( BlightCard card ) => new( card.Name, Clean( card.Description ), card.Side2BlightPerPlayer, card is StillHealthyBlightCard );

	static LogMoveView MoveOf( TokenMovedArgs moved ) => new(
		moved.Added is SpiritPresenceToken presence ? "Presence:" + presence.Self.SpiritName : moved.Added.Img.ToString(),
		( moved.From as Space )?.SpaceSpec.Label, ( moved.To as Space )?.SpaceSpec.Label, moved.Count );

	static LogInvaderView? InvaderOf( ILogEntry entry, string text ) => entry switch {
		SpaceExplored explored => new( "explore", explored.Space.Label, explored.Source?.Label ),
		RavageEntry { Exchange: [var first, ..] } => new( "ravage", first.Space.SpaceSpec.Label ),
		// (a build is a plain message, "A3: Town"; "A3: build stopped by ..." is not one)
		InvaderActionEntry when BuiltLine.Match( text ) is { Success: true } built => new( "build", built.Groups[1].Value ),
		_ => null,
	};

	static readonly Regex BuiltLine = new( "^([A-Z][0-9]+): (Town|City)$" );

	/// <summary> The engine writes for a console: some messages underline words on a second line of ^ marks. Drop those and the blank ends. </summary>
	static string Clean( string text ) => string.Join( "\n", text.Split( ["\r\n", "\n"], StringSplitOptions.None )
		.Where( line => !( line.Contains( '^' ) && line.All( c => c == '^' || char.IsWhiteSpace( c ) ) ) )
		.Select( line => line.TrimEnd() ) )
		.Trim();

	static string KindOf( ILogEntry entry ) => entry switch {
		GameOverLogEntry or IslandBlighted or PresenceDestroyed => "bad",
		InvaderActionEntry or RavageEntry or SpaceExplored => "invaders",
		Log.Phase or Round => "phase",
		BlightOnCardChanged or FearCardRevealed or FearGenerated => "fear-blight",
		_ => "other",
	};
}
