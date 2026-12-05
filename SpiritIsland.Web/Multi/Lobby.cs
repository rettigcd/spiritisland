namespace SpiritIsland.Web.Multi;

/// <summary> What the creator of a multiplayer game chooses for the whole table. </summary>
/// <param name="Seats">How many players (and so spirits and boards).</param>
/// <param name="Seed">Null picks a random one when the game starts.</param>
public sealed record LobbySettings( int Seats = 2, string? Adversary = null, int AdversaryLevel = 0, int? Seed = null, bool CommandTheBeasts = true );

/// <summary> One place at the table. It is free until a player claims it, which gives the player its secret token. </summary>
/// <param name="Spirit">A spirit's name, <see cref="Lobby.RandomSpirit"/>, or null when not chosen yet.</param>
/// <param name="Board">A board's name or <see cref="Lobby.RandomBoard"/>; null is the same as Random, which every seat starts with. No two seats hold the same named board.</param>
public sealed record LobbySeat( string? Token = null, string? Name = null, string? Spirit = null, string[]? Aspects = null, string? Board = null ) {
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
	public const string RandomBoard = "Random";
}

// What a client sees of a lobby: never anybody's token.
public sealed record LobbySeatView( bool Claimed, string? Name, string? Spirit, string[] Aspects, string? Board );
public sealed record LobbyView( string Id, LobbySettings Settings, LobbySeatView[] Seats, bool Started, int? YourSeat, bool Ready );

public sealed record CreateLobbyRequest( string Name, LobbySettings? Settings = null );
public sealed record CreatedLobbyView( LobbyView Lobby, string Token );
public sealed record JoinLobbyRequest( string Name );
public sealed record JoinedView( int Seat, string Token );
public sealed record ChooseSpiritRequest( string? Spirit, string[]? Aspects = null );
public sealed record StartedView( string GameId );
public sealed record ChooseBoardRequest( string? Board );

/// <param name="Seat">The number of the seat whose player is to go.</param>
public sealed record RemovePlayerRequest( int Seat );

/// <summary> The board asked for was taken by another seat first. </summary>
/// <param name="FreeBoards">The boards nobody holds now (and the player's own, if they have one): choose again from these.</param>
public sealed record BoardTakenView( string Error, string[] FreeBoards );

public enum LobbyFailure { NotFound, Forbidden, Conflict, Invalid }

public class LobbyException( LobbyFailure failure, string message ) : Exception( message ) {
	public LobbyFailure Failure { get; } = failure;
}

public sealed class BoardTakenException( string board, string[] freeBoards ) : LobbyException( LobbyFailure.Conflict, $"Board {board} has just been taken. Choose another." ) {
	public string[] FreeBoards { get; } = freeBoards;
}
