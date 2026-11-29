namespace SpiritIsland.Web.Multi;

/// <summary> What the creator of a multiplayer game chooses for the whole table. </summary>
/// <param name="Seats">How many players (and so spirits and boards).</param>
/// <param name="Seed">Null picks a random one when the game starts.</param>
/// <param name="Boards">The board of each seat, in seat order (their places on the island follow from how many there are); null gives A, B, C, D by seat.</param>
/// <param name="RandomBoards">The boards are drawn when the game starts (and <paramref name="Boards"/> is not used).</param>
public sealed record LobbySettings( int Seats = 2, string? Adversary = null, int AdversaryLevel = 0, int? Seed = null, bool CommandTheBeasts = false, string[]? Boards = null, bool RandomBoards = false );

/// <summary> One place at the table. It is free until a player claims it, which gives the player its secret token. </summary>
/// <param name="Spirit">A spirit's name, <see cref="Lobby.RandomSpirit"/>, or null when not chosen yet.</param>
public sealed record LobbySeat( string? Token = null, string? Name = null, string? Spirit = null, string? Aspect = null ) {
	public bool Claimed => Token is not null;
}

/// <summary>
/// A game that is being set up (docs/web-multi-player/plan.md, step 2): no engine yet. Seat 0 is the creator's. When the creator starts the
/// game the lobby becomes a <see cref="MultiGameRecord"/> with the same id and the same tokens, and this record is only kept as "started".
/// </summary>
public sealed record LobbyRecord( string Id, LobbySettings Settings, LobbySeat[] Seats, bool Started = false );

public static class Lobby {
	public const string RandomSpirit = "Random";
	public const int MinSeats = 2;
	public const int MaxSeats = 4;
	/// <summary> Boards in the order the seats get them: seat 0 gets A, and so on. </summary>
	public static readonly string[] BoardsBySeat = ["A", "B", "C", "D"];
}

// What a client sees of a lobby: never anybody's token.
public sealed record LobbySeatView( bool Claimed, string? Name, string? Spirit, string? Aspect );
public sealed record LobbyView( string Id, LobbySettings Settings, LobbySeatView[] Seats, bool Started, int? YourSeat, bool Ready );

public sealed record CreateLobbyRequest( string Name, LobbySettings? Settings = null );
public sealed record CreatedLobbyView( LobbyView Lobby, string Token );
public sealed record JoinLobbyRequest( string Name );
public sealed record JoinedView( int Seat, string Token );
public sealed record ChooseSpiritRequest( string? Spirit, string? Aspect = null );
public sealed record StartedView( string GameId );

public enum LobbyFailure { NotFound, Forbidden, Conflict, Invalid }

public sealed class LobbyException( LobbyFailure failure, string message ) : Exception( message ) {
	public LobbyFailure Failure { get; } = failure;
}
