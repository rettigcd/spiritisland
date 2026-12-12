namespace SpiritIsland;

public static class BoardExtesnsion {

	static public Spirit FindSpirit( this Board board ) {
		var gameState = GameState.Current;
		int index = 0;
		foreach(Board b in gameState.Island.Boards) {
			// A board beyond the spirits' (Dream of the Untouched Land adds one) has no spirit of its own: the first one acts for it.
			if(b == board)
				return index < gameState.Spirits.Length ? gameState.Spirits[index] : gameState.Spirits[0];
			++index;
		}
		return gameState.Spirits[0];
	}

	static public SpaceToken[] FindTokens( this Board board, params ITokenClass[] tokenClasses ) {
		return board.Spaces
			.SelectMany( s => s.ScopeSpace.SpaceTokensOfAnyTag( tokenClasses ) )
			.ToArray();
	}

}