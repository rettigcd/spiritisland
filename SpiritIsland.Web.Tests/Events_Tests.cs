using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SpiritIsland.Basegame;
using SpiritIsland.Web.Endpoints;
using SpiritIsland.Web.Multi;

namespace SpiritIsland.Web.Tests;

/// <summary> Step 6 of docs/web-multi-player/plan.md: a stream that says a lobby or table changed. </summary>
public class Events_Tests( GamesFactory factory ) : IClassFixture<GamesFactory> {

	readonly HttpClient _http = factory.CreateClient();

	HttpRequestMessage Get( string url, string? token = null ) {
		var request = new HttpRequestMessage( HttpMethod.Get, url );
		if( token is not null ) request.Headers.Add( LobbyEndpoints.SeatTokenHeader, token );
		return request;
	}

	/// <summary> An open stream: a background reader turns its lines into events, so waiting for one can time out without breaking the stream. </summary>
	sealed class Stream : IDisposable {
		readonly HttpResponseMessage _response;
		readonly StreamReader _reader;
		readonly System.Threading.Channels.Channel<long> _events = System.Threading.Channels.Channel.CreateUnbounded<long>();

		public Stream( HttpResponseMessage response, StreamReader reader ) {
			_response = response;
			_reader = reader;
			_ = Task.Run( async () => {
				try {
					string? name = null;
					while( await reader.ReadLineAsync() is { } line ) {
						if( line.StartsWith( "event: " ) ) name = line[7..];
						else if( line.StartsWith( "data: " ) && name == "changed" )
							_events.Writer.TryWrite( System.Text.Json.JsonDocument.Parse( line[6..] ).RootElement.GetProperty( "revision" ).GetInt64() );
					}
				}
				catch( Exception ) { /* disposed */ }
				_events.Writer.TryComplete();
			} );
		}

		public async Task<long> NextAsync( int seconds = 10 ) {
			using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( seconds ) );
			return await _events.Reader.ReadAsync( timeout.Token );
		}

		/// <summary> Reads (and drops) events until none comes for a moment: opening a stream is itself announced to the others (they see who is present). </summary>
		public async Task<long> SettleAsync() {
			long last = 0;
			try { while( true ) last = await NextAsync( seconds: 1 ); }
			catch( OperationCanceledException ) { return last; }
		}

		public void Dispose() { _response.Dispose(); _reader.Dispose(); }
	}

	async Task<Stream> OpenAsync( string url, string? token = null ) {
		HttpResponseMessage response = await _http.SendAsync( Get( url, token ), HttpCompletionOption.ResponseHeadersRead );
		response.StatusCode.ShouldBe( HttpStatusCode.OK );
		response.Content.Headers.ContentType!.MediaType.ShouldBe( "text/event-stream" );
		return new Stream( response, new StreamReader( await response.Content.ReadAsStreamAsync() ) );
	}

	async Task WaitForWatchersAsync( string id, int count ) {
		ChangeHub hub = factory.Services.GetRequiredService<ChangeHub>();
		for( int i = 0; i < 200 && hub.WatcherCount( id ) < count; ++i ) await Task.Delay( 10 );
		hub.WatcherCount( id ).ShouldBe( count );
	}

	[Fact]
	public async Task ALobbyWatcher_IsToldWhenSomebodyJoins_AndWhenTheGameStarts() {
		var created = ( await ( await _http.PostAsJsonAsync( "/api/lobbies", new CreateLobbyRequest( "Ann", new LobbySettings( Seats: 2 ) ) ) ).Content.ReadFromJsonAsync<CreatedLobbyView>() )!;
		string id = created.Lobby.Id;
		using Stream stream = await OpenAsync( $"/api/lobbies/{id}/events" );
		long first = await stream.NextAsync(); // the state as it is when the watcher arrives
		await WaitForWatchersAsync( id, 1 );

		var bo = ( await ( await _http.PostAsJsonAsync( $"/api/lobbies/{id}/join", new JoinLobbyRequest( "Bo" ) ) ).Content.ReadFromJsonAsync<JoinedView>() )!;
		long afterJoin = await stream.NextAsync();
		afterJoin.ShouldBeGreaterThan( first );

		var annSpirit = new HttpRequestMessage( HttpMethod.Put, $"/api/lobbies/{id}/spirit" ) { Content = JsonContent.Create( new ChooseSpiritRequest( RiverSurges.Name ) ) };
		annSpirit.Headers.Add( LobbyEndpoints.SeatTokenHeader, created.Token );
		await _http.SendAsync( annSpirit );
		( await stream.NextAsync() ).ShouldBeGreaterThan( afterJoin );
		bo.Seat.ShouldBe( 1 );
	}

	[Fact]
	public async Task ATableWatcher_IsToldWhenTheGameChanges_NotWhenItIsOnlyLooked()
	{
		var (id, tokens) = await StartedTableAsync();
		using Stream ann = await OpenAsync( $"/api/tables/{id}/events", tokens[0] );
		using Stream bo = await OpenAsync( $"/api/tables/{id}/events", tokens[1] );
		await WaitForWatchersAsync( id, 2 );
		long annFirst = await ann.SettleAsync(); // (each seat is told when the other connects)
		long boFirst = await bo.SettleAsync();

		// the first look moves a seat that has nothing to do on (it is done with Init): that is a change, and both seats are told
		( await _http.SendAsync( Get( $"/api/tables/{id}", tokens[0] ) ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		long annSecond = await ann.NextAsync();
		long boSecond = await bo.NextAsync();
		annSecond.ShouldBeGreaterThan( annFirst );
		boSecond.ShouldBeGreaterThan( boFirst );

		// looking again is not
		( await _http.SendAsync( Get( $"/api/tables/{id}", tokens[0] ) ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		( await _http.SendAsync( Get( $"/api/tables/{id}", tokens[0] ) ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		await Should.ThrowAsync<OperationCanceledException>( () => ann.NextAsync( seconds: 1 ) );

		// an action is
		await ActAsync( id, tokens[1] );
		( await ann.NextAsync() ).ShouldBeGreaterThan( annSecond );
		( await bo.NextAsync() ).ShouldBeGreaterThan( boSecond );
	}

	[Fact]
	public async Task ATableStream_IsOnlyForItsSeats() {
		var (id, tokens) = await StartedTableAsync();

		( await _http.SendAsync( Get( $"/api/tables/{id}/events" ), HttpCompletionOption.ResponseHeadersRead ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		( await _http.SendAsync( Get( $"/api/tables/{id}/events", "not-a-token" ), HttpCompletionOption.ResponseHeadersRead ) ).StatusCode.ShouldBe( HttpStatusCode.Forbidden );
		( await _http.SendAsync( Get( "/api/tables/nosuchgame/events", tokens[0] ), HttpCompletionOption.ResponseHeadersRead ) ).StatusCode.ShouldBe( HttpStatusCode.NotFound );
		( await _http.SendAsync( Get( "/api/lobbies/nosuchgame/events" ), HttpCompletionOption.ResponseHeadersRead ) ).StatusCode.ShouldBe( HttpStatusCode.NotFound );
	}

	[Fact]
	public async Task AQuietStream_SendsAKeepAliveLine() {
		var (id, tokens) = await StartedTableAsync();
		TimeSpan before = EventEndpoints.KeepAlive;
		EventEndpoints.KeepAlive = TimeSpan.FromMilliseconds( 200 );
		try {
			HttpResponseMessage response = await _http.SendAsync( Get( $"/api/tables/{id}/events", tokens[0] ), HttpCompletionOption.ResponseHeadersRead );
			using var reader = new StreamReader( await response.Content.ReadAsStreamAsync() );
			using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 10 ) );
			bool sawKeepAlive = false;
			while( !sawKeepAlive && await reader.ReadLineAsync( timeout.Token ) is { } line )
				sawKeepAlive = line.StartsWith( ": keep-alive" );
			sawKeepAlive.ShouldBeTrue();
		}
		finally {
			EventEndpoints.KeepAlive = before;
		}
	}

	[Fact]
	public async Task AnOpenStream_Ends_WhenTheServerStartsToStop() {
		// (a stream that only ended when the browser went away made the server wait for it, up to its shutdown timeout)
		using var server = new GamesFactory(); // its own server: this one is stopped
		HttpClient http = server.CreateClient();
		var created = ( await ( await http.PostAsJsonAsync( "/api/lobbies", new CreateLobbyRequest( "Ann", new LobbySettings( Seats: 2 ) ) ) ).Content.ReadFromJsonAsync<CreatedLobbyView>() )!;
		HttpResponseMessage response = await http.SendAsync( Get( $"/api/lobbies/{created.Lobby.Id}/events" ), HttpCompletionOption.ResponseHeadersRead );
		using var reader = new StreamReader( await response.Content.ReadAsStreamAsync() );
		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 5 ) );
		( await reader.ReadLineAsync( timeout.Token ) ).ShouldBe( "event: changed" ); // the stream is up

		server.Services.GetRequiredService<Microsoft.Extensions.Hosting.IHostApplicationLifetime>().StopApplication();

		while( await reader.ReadLineAsync( timeout.Token ) is not null ) { } // it comes to its end (it times out here if it stays open)
	}

	// ---- a started table, and one action to change it ----

	async Task<(string Id, string[] Tokens)> StartedTableAsync() {
		var created = ( await ( await _http.PostAsJsonAsync( "/api/lobbies", new CreateLobbyRequest( "Ann", new LobbySettings( Seats: 2, Seed: 5 ) ) ) ).Content.ReadFromJsonAsync<CreatedLobbyView>() )!;
		string id = created.Lobby.Id;
		var bo = ( await ( await _http.PostAsJsonAsync( $"/api/lobbies/{id}/join", new JoinLobbyRequest( "Bo" ) ) ).Content.ReadFromJsonAsync<JoinedView>() )!;
		foreach( (string token, string spirit) in new[] { (created.Token, RiverSurges.Name), (bo.Token, VitalStrength.Name) } ) {
			var choose = new HttpRequestMessage( HttpMethod.Put, $"/api/lobbies/{id}/spirit" ) { Content = JsonContent.Create( new ChooseSpiritRequest( spirit ) ) };
			choose.Headers.Add( LobbyEndpoints.SeatTokenHeader, token );
			await _http.SendAsync( choose );
		}
		foreach( (string token, string board) in new[] { (created.Token, "A"), (bo.Token, "B") } ) {
			var choose = new HttpRequestMessage( HttpMethod.Put, $"/api/lobbies/{id}/board" ) { Content = JsonContent.Create( new ChooseBoardRequest( board ) ) };
			choose.Headers.Add( LobbyEndpoints.SeatTokenHeader, token );
			await _http.SendAsync( choose );
		}
		var start = new HttpRequestMessage( HttpMethod.Post, $"/api/lobbies/{id}/start" );
		start.Headers.Add( LobbyEndpoints.SeatTokenHeader, created.Token );
		( await _http.SendAsync( start ) ).StatusCode.ShouldBe( HttpStatusCode.OK );
		return (id, [created.Token, bo.Token]);
	}

	/// <summary> The seat takes the first action of its menu, answering its own decisions with the first option. </summary>
	async Task ActAsync( string id, string token ) {
		var view = ( await _http.SendAsync( Get( $"/api/tables/{id}", token ) ) ).Content.ReadFromJsonAsync<TableView>().Result!;
		view.Menu.Actions.ShouldNotBeEmpty();
		var picks = new List<string>();
		for( int attempt = 0; attempt < 30; ++attempt ) {
			var submit = new HttpRequestMessage( HttpMethod.Post, $"/api/tables/{id}/submit" ) { Content = JsonContent.Create( new SubmitRequest( view.Version, view.Menu.Actions[0], [.. picks] ) ) };
			submit.Headers.Add( LobbyEndpoints.SeatTokenHeader, token );
			var result = ( await _http.SendAsync( submit ) ).Content.ReadFromJsonAsync<SubmitView>().Result!;
			if( result.Outcome != "Incomplete" ) { result.Outcome.ShouldBe( "Accepted" ); return; }
			picks.Add( result.Next!.Decision.Options[0].Id );
		}
		throw new InvalidOperationException( "an action never finished" );
	}
}
