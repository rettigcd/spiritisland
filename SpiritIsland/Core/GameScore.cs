namespace SpiritIsland;

/// <summary>
/// The game's official optional score (Rules Reference v1.2, "Scoring (Optional)", rulebook p23), with its parts.
/// Victory: 5 x Difficulty, +10, +2 per Invader Card remaining in the deck, +1 per X living Dahan, -1 per X Blight on the island.
/// Defeat: 2 x Difficulty, +1 per Invader Card not in the deck, +1 per X living Dahan, -1 per X Blight on the island.
/// X is the number of players.
/// </summary>
/// <param name="InvaderCardsInDeck">Cards not yet drawn.</param>
/// <param name="InvaderCardsOut">Cards drawn: in the discard and face up under the Invader actions.</param>
public record GameScore( int Total, bool Victory, int Difficulty, int InvaderCardsInDeck, int InvaderCardsOut, int Dahan, int Blight, int Players ) {

	/// <summary> Scores the game as it stands; treated as a defeat unless the game was won. Reads state through the ambient ActionScope. </summary>
	public static GameScore Of( GameState gs ) {
		bool victory = gs.Result?.Result == GameOverResult.Victory;
		int difficulty = gs.Adversary?.ActiveLevels.LastOrDefault()?.Difficulty ?? 0;
		InvaderDeck deck = gs.InvaderDeck;
		int inDeck = deck.UnrevealedCards.Count;
		int outOfDeck = deck.Discards.Count + deck.ActiveSlots.Sum( s => s.Cards.Count );
		Space[] spaces = [.. gs.Spaces_Existing];
		int dahan = spaces.Sum( s => s.Dahan.CountAll );
		int blight = spaces.Sum( s => s[Token.Blight] );
		int players = Math.Max( 1, gs.Spirits.Length );
		return Calc( victory, difficulty, inDeck, outOfDeck, dahan, blight, players );
	}

	public static GameScore Calc( bool victory, int difficulty, int invaderCardsInDeck, int invaderCardsOut, int dahan, int blight, int players ) {
		int total = victory
			? 5 * difficulty + 10 + 2 * invaderCardsInDeck
			: 2 * difficulty + invaderCardsOut;
		total += dahan / players - blight / players;
		return new GameScore( total, victory, difficulty, invaderCardsInDeck, invaderCardsOut, dahan, blight, players );
	}
}
