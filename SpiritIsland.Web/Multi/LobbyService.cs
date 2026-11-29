using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using SpiritIsland.Web.Oracle;

namespace SpiritIsland.Web.Multi;

/// <summary> Where lobbies are kept: one JSON file each. </summary>
public interface ILobbyFiles {
	string NewId();
	LobbyRecord? Read( string id );
	void Write( LobbyRecord record );
}

public sealed class LobbyFiles( string directory ) : ILobbyFiles {

	public string NewId() => Guid.NewGuid().ToString( "N" )[..8];

	public LobbyRecord? Read( string id )
		=> IsValidId( id ) && File.Exists( PathOf( id ) ) ? JsonSerializer.Deserialize<LobbyRecord>( File.ReadAllText( PathOf( id ) ) ) : null;

	public void Write( LobbyRecord record ) {
		Directory.CreateDirectory( directory );
		string temp = PathOf( record.Id ) + ".tmp"; // a crash mid-write leaves the previous save intact
		File.WriteAllText( temp, JsonSerializer.Serialize( record ) );
		for( int attempt = 1; ; ++attempt ) {
			try {
				File.Move( temp, PathOf( record.Id ), overwrite: true );
				return;
			} catch( Exception ex ) when( ex is UnauthorizedAccessException or IOException && attempt < 5 ) {
				Thread.Sleep( 20 * attempt );
			}
		}
	}

	static bool IsValidId( string id ) => id.Length is > 0 and <= 32 && id.All( char.IsAsciiLetterOrDigit );

	string PathOf( string id ) => Path.Combine( directory, id + ".json" );
}

/// <summary>
/// The setup of a multiplayer game before it starts: the creator makes a lobby, other players claim its free seats, each seat picks a
/// spirit, and the creator (seat 0) starts the game. Calls on one lobby run one at a time.
/// </summary>
public sealed class LobbyService( ILobbyFiles lobbies, MultiGameHost games, ChangeHub? hub = null ) {

	/// <summary> Makes a lobby with the creator in seat 0. </summary>
	public async Task<(LobbyView View, string Token)> CreateAsync( string creatorName, LobbySettings settings ) {
		Validate( settings );
		string token = NewToken();
		LobbySeat[] seats = [new LobbySeat( token, Named( creatorName ) ), .. Enumerable.Repeat( new LobbySeat(), settings.Seats - 1 )];
		var record = new LobbyRecord( lobbies.NewId(), settings, seats );
		lobbies.Write( record );
		return (ViewOf( record, token ), token);
	}

	/// <summary> The lobby as the holder of <paramref name="token"/> (or anybody, if null) sees it. </summary>
	public Task<LobbyView> GetAsync( string id, string? token ) => RunAsync( id, record => (record, ViewOf( record, token )) );

	public Task<JoinedView> JoinAsync( string id, string name ) => RunAsync( id, record => {
		RequireOpen( record );
		int seat = Array.FindIndex( record.Seats, s => !s.Claimed );
		if( seat < 0 ) throw new LobbyException( LobbyFailure.Conflict, "The table is full." );
		string token = NewToken();
		return (With( record, seat, record.Seats[seat] with { Token = token, Name = Named( name ) } ), new JoinedView( seat, token ));
	} );

	/// <summary> A player gives up the seat (the creator cannot: the lobby has no one to start it). </summary>
	public Task LeaveAsync( string id, string token ) => RunAsync( id, record => {
		RequireOpen( record );
		int seat = SeatOf( record, token );
		if( seat == 0 ) throw new LobbyException( LobbyFailure.Conflict, "The creator cannot leave the table." );
		return (With( record, seat, new LobbySeat() ), true);
	} );

	public Task<LobbyView> ChooseSpiritAsync( string id, string token, ChooseSpiritRequest request ) => RunAsync( id, record => {
		RequireOpen( record );
		int seat = SeatOf( record, token );
		string? spirit = request.Spirit;
		string? aspect = request.Aspect;
		if( spirit is null ) aspect = null;
		else if( spirit != Lobby.RandomSpirit ) {
			if( !GameSetup.Spirits.Contains( spirit ) )
				throw new LobbyException( LobbyFailure.Invalid, $"Unknown spirit '{spirit}'." );
			if( record.Seats.Where( ( s, i ) => i != seat ).Any( s => s.Spirit == spirit ) )
				throw new LobbyException( LobbyFailure.Conflict, $"{spirit} is already taken." );
			if( aspect is not null && !GameSetup.Builder.AspectsFor( spirit ).Any( a => a.Aspect == aspect ) )
				throw new LobbyException( LobbyFailure.Invalid, $"{spirit} has no aspect '{aspect}'." );
		}
		else aspect = null;
		LobbyRecord changed = With( record, seat, record.Seats[seat] with { Spirit = spirit, Aspect = aspect } );
		return (changed, ViewOf( changed, token ));
	} );

	/// <summary> Only the creator. Fewer seats than are claimed is refused; fewer than there are seats drops free seats from the end. </summary>
	public Task<LobbyView> ChangeSettingsAsync( string id, string token, LobbySettings settings ) => RunAsync( id, record => {
		RequireOpen( record );
		RequireCreator( record, token );
		if( settings.Boards is { } kept && kept.Length != settings.Seats ) settings = settings with { Boards = null }; // (a board choice made for another number of seats no longer fits: the creator chooses again)
		Validate( settings );
		LobbySeat[] seats = record.Seats;
		if( settings.Seats < seats.Length ) {
			if( seats.Skip( settings.Seats ).Any( s => s.Claimed ) )
				throw new LobbyException( LobbyFailure.Conflict, "A player is sitting in a seat that would be removed." );
			seats = seats[..settings.Seats];
		}
		else if( seats.Length < settings.Seats )
			seats = [.. seats, .. Enumerable.Repeat( new LobbySeat(), settings.Seats - seats.Length )];
		LobbyRecord changed = record with { Settings = settings, Seats = seats };
		return (changed, ViewOf( changed, token ));
	} );

	/// <summary> Only the creator, when every seat is taken and has a spirit. Builds the game, which has this lobby's id and seats. </summary>
	public async Task<StartedView> StartAsync( string id, string token ) {
		SemaphoreSlim gate = GateFor( id );
		await gate.WaitAsync();
		try {
			LobbyRecord record = lobbies.Read( id ) ?? throw NotFound( id );
			RequireOpen( record );
			RequireCreator( record, token );
			if( !IsReady( record ) )
				throw new LobbyException( LobbyFailure.Conflict, "Every seat needs a player and a spirit before the game can start." );

			int seed = record.Settings.Seed ?? Random.Shared.Next();
			string[] spirits = ResolveRandomSpirits( record, seed );
			GameConfiguration config = new GameConfiguration { ShuffleNumber = seed, CommandTheBeasts = record.Settings.CommandTheBeasts }
				.ConfigSpirits( spirits )
				.ConfigBoards( BoardsFor( record.Settings, spirits.Length, seed ) );
			AspectConfigKey[] aspects = [.. record.Seats.Select( ( s, i ) => (Seat: s, Spirit: spirits[i]) )
				.Where( x => x.Seat.Aspect is not null ).Select( x => new AspectConfigKey( x.Spirit, x.Seat.Aspect! ) )];
			if( aspects.Length > 0 ) config.ConfigAspects( aspects );
			if( record.Settings.Adversary is not null ) config.ConfigAdversary( record.Settings.Adversary, record.Settings.AdversaryLevel );

			SeatRecord[] seats = [.. record.Seats.Select( s => new SeatRecord( s.Token!, s.Name! ) )];
			await games.CreateAsync( config, seats, id );
			lobbies.Write( record with { Started = true } );
			hub?.Publish( id ); // the lobby is over and the table has begun: the same id
			return new StartedView( id );
		}
		finally {
			gate.Release();
		}
	}

	#region helpers

	async Task<T> RunAsync<T>( string id, Func<LobbyRecord, (LobbyRecord Changed, T Result)> change ) {
		SemaphoreSlim gate = GateFor( id );
		await gate.WaitAsync();
		try {
			LobbyRecord record = lobbies.Read( id ) ?? throw NotFound( id );
			(LobbyRecord changed, T result) = change( record );
			if( !ReferenceEquals( changed, record ) ) { lobbies.Write( changed ); hub?.Publish( id ); }
			return result;
		}
		finally {
			gate.Release();
		}
	}

	/// <summary> The boards of the game: drawn (not repeated) when the table asked for random ones, else the chosen ones, else A, B, C, D by seat. </summary>
	static string[] BoardsFor( LobbySettings settings, int seats, int seed ) {
		if( settings.RandomBoards ) {
			var rng = new Random( seed ^ 0x5EED );
			return [.. GameSetup.Boards.OrderBy( _ => rng.Next() ).Take( seats )];
		}
		return settings.Boards is { } chosen && chosen.Length == seats ? chosen : Lobby.BoardsBySeat[..seats];
	}

	static string[] ResolveRandomSpirits( LobbyRecord record, int seed ) {
		var rng = new Random( seed );
		var free = new Queue<string>( GameSetup.Spirits.Except( record.Seats.Select( s => s.Spirit! ) ).OrderBy( _ => rng.Next() ) );
		return [.. record.Seats.Select( s => s.Spirit == Lobby.RandomSpirit ? free.Dequeue() : s.Spirit! )];
	}

	static bool IsReady( LobbyRecord record ) => record.Seats.All( s => s.Claimed && s.Spirit is not null );

	static LobbyView ViewOf( LobbyRecord record, string? token ) => new(
		record.Id, record.Settings,
		[.. record.Seats.Select( s => new LobbySeatView( s.Claimed, s.Name, s.Spirit, s.Aspect ) )],
		record.Started,
		token is null ? null : record.Seats.Select( ( s, i ) => (s, i) ).Where( x => x.s.Token == token ).Select( x => (int?)x.i ).FirstOrDefault(),
		IsReady( record ) );

	static LobbyRecord With( LobbyRecord record, int seat, LobbySeat value ) {
		LobbySeat[] seats = [.. record.Seats];
		seats[seat] = value;
		return record with { Seats = seats };
	}

	static int SeatOf( LobbyRecord record, string token ) {
		int seat = Array.FindIndex( record.Seats, s => s.Token is not null && s.Token == token );
		return seat >= 0 ? seat : throw new LobbyException( LobbyFailure.Forbidden, "That token does not belong to a seat at this table." );
	}

	static void RequireCreator( LobbyRecord record, string token ) {
		if( SeatOf( record, token ) != 0 ) throw new LobbyException( LobbyFailure.Forbidden, "Only the creator can do that." );
	}

	static void RequireOpen( LobbyRecord record ) {
		if( record.Started ) throw new LobbyException( LobbyFailure.Conflict, "The game has already started." );
	}

	static void Validate( LobbySettings settings ) {
		if( settings.Seats is < Lobby.MinSeats or > Lobby.MaxSeats )
			throw new LobbyException( LobbyFailure.Invalid, $"A game has {Lobby.MinSeats} to {Lobby.MaxSeats} seats." );
		if( settings.Boards is { } boards ) {
			if( boards.Length != settings.Seats )
				throw new LobbyException( LobbyFailure.Invalid, "There must be one board for each seat." );
			if( boards.Any( board => !GameSetup.Boards.Contains( board ) ) )
				throw new LobbyException( LobbyFailure.Invalid, $"Unknown board. Options: {string.Join( ", ", GameSetup.Boards )}" );
			if( boards.Distinct().Count() != boards.Length )
				throw new LobbyException( LobbyFailure.Invalid, "Two seats cannot have the same board." );
		}
		if( string.IsNullOrEmpty( settings.Adversary ) ) return;
		if( !GameSetup.Adversaries.TryGetValue( settings.Adversary, out int[]? levels ) )
			throw new LobbyException( LobbyFailure.Invalid, $"Unknown adversary '{settings.Adversary}'." );
		if( !levels.Contains( settings.AdversaryLevel ) )
			throw new LobbyException( LobbyFailure.Invalid, $"Adversary level must be one of: {string.Join( ", ", levels )}" );
	}

	static string Named( string name ) {
		name = name?.Trim() ?? "";
		if( name.Length is 0 or > 30 ) throw new LobbyException( LobbyFailure.Invalid, "A name is 1 to 30 characters." );
		return name;
	}

	static LobbyException NotFound( string id ) => new( LobbyFailure.NotFound, $"No game '{id}'." );

	static string NewToken() => Convert.ToHexString( RandomNumberGenerator.GetBytes( 16 ) ).ToLowerInvariant();

	SemaphoreSlim GateFor( string id ) => _gates.GetOrAdd( id, _ => new SemaphoreSlim( 1, 1 ) );
	readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new();

	#endregion
}
