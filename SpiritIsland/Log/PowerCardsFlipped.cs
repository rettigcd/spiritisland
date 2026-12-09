namespace SpiritIsland.Log;

/// <summary>
/// Power cards were flipped off a deck in an action, so the player has seen them. A client that lets the player undo picks uses it to stop them
/// undoing the pick that drew the cards (and so looking at more cards than the rules allow).
/// </summary>
public class PowerCardsFlipped( int count ) : ILogEntry {
	public int Count => count;
	public LogLevel Level => LogLevel.Debug;
	public string Msg( LogLevel _ ) => $"{count} power card{(count == 1 ? "" : "s")} flipped.";
}
