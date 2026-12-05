using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpiritIsland.Basegame;
using SpiritIsland.Web.Endpoints;
using SpiritIsland.Web.Multi;

namespace SpiritIsland.Web.Tests;

/// <summary> A second server over the same games directory: what a restart of the server looks like to a table. </summary>
public sealed class SharedDirectoryFactory( string gamesDir ) : WebApplicationFactory<Program> {
	protected override void ConfigureWebHost( IWebHostBuilder builder ) => builder.UseSetting( "GamesDir", gamesDir );
	protected override void ConfigureClient( HttpClient client ) => client.DefaultRequestHeaders.Add( AccessToken.HeaderName, AccessToken.Value );
}

/// <summary>
/// The things that happen to a table that a client has to survive (docs/web-multi-player/plan.md): picks built against a game that has moved on,
/// a connection that drops and comes back, and a server that restarts in the middle of building an action.
/// </summary>
public class TableScenarios_Tests( GamesFactory factory ) : IClassFixture<GamesFactory> {

	readonly HttpClient _http = factory.CreateClient();

	static HttpRequestMessage Request( HttpMethod method, string url, string? token, object? body = null ) {
		var request = new HttpRequestMessage( method, url );
		if( token is not null ) request.Headers.Add( LobbyEndpoints.SeatTokenHeader, token );
		if( body is not null ) request.Content = JsonContent.Create( body );
		return request;
	}

	static async Task<T> CallAsync<T>( HttpClient http, HttpMethod method, string url, string? token, object? body = null ) {
		HttpResponseMessage response = await http.SendAsync( Request( method, url, token, body ) );
		response.StatusCode.ShouldBe( HttpStatusCode.OK, await response.Content.ReadAsStringAsync() );
		return ( await response.Content.ReadFromJsonAsync<T>() )!;
	}

	Task<T> CallAsync<T>( HttpMethod method, string url, string? token, object? body = null ) => CallAsync<T>( _http, method, url, token, body );

	async Task<(string Id, string[] Tokens)> StartedTableAsync() {
		var created = await CallAsync<CreatedLobbyView>( HttpMethod.Post, "/api/lobbies", null, new CreateLobbyRequest( "Ann", new LobbySettings( Seats: 2, Seed: 5 ) ) );
		string id = created.Lobby.Id;
		var bo = await CallAsync<JoinedView>( HttpMethod.Post, $"/api/lobbies/{id}/join", null, new JoinLobbyRequest( "Bo" ) );
		await CallAsync<LobbyView>( HttpMethod.Put, $"/api/lobbies/{id}/spirit", created.Token, new ChooseSpiritRequest( RiverSurges.Name ) );
		await CallAsync<LobbyView>( HttpMethod.Put, $"/api/lobbies/{id}/spirit", bo.Token, new ChooseSpiritRequest( VitalStrength.Name ) );
		await CallAsync<LobbyView>( HttpMethod.Put, $"/api/lobbies/{id}/board", created.Token, new ChooseBoardRequest( "A" ) );
		await CallAsync<LobbyView>( HttpMethod.Put, $"/api/lobbies/{id}/board", bo.Token, new ChooseBoardRequest( "B" ) );
		await CallAsync<StartedView>( HttpMethod.Post, $"/api/lobbies/{id}/start", created.Token );
		return (id, [created.Token, bo.Token]);
	}

	/// <summary> The seat takes the first action of its menu, answering its own decisions with the first option. Returns the table after it. </summary>
	static async Task<TableView> ActAsync( HttpClient http, string id, string token, int? builtOnVersion = null ) {
		TableView view = await CallAsync<TableView>( http, HttpMethod.Get, $"/api/tables/{id}", token );
		view.Menu.Actions.ShouldNotBeEmpty();
		var picks = new List<string>();
		for( int attempt = 0; attempt < 30; ++attempt ) {
			SubmitView done = await CallAsync<SubmitView>( http, HttpMethod.Post, $"/api/tables/{id}/submit", token, new SubmitRequest( builtOnVersion ?? view.Version, view.Menu.Actions[0], [.. picks] ) );
			if( done.Outcome != "Incomplete" ) return done.Table;
			picks.Add( done.Next!.Decision.Options[0].Id );
		}
		throw new InvalidOperationException( "an action never finished" );
	}

	/// <summary> Brings the table to the start of Growth, where both seats have actions to take. </summary>
	async Task<(string Id, string[] Tokens)> AtGrowthAsync() {
		(string id, string[] tokens) = await StartedTableAsync();
		await CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", tokens[0] ); // River has no starting action
		await ActAsync( _http, id, tokens[1] ); // Bo places his starting presence
		( await CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", tokens[0] ) ).Step.ShouldBe( "Growth" );
		return (id, tokens);
	}

	[Fact]
	public async Task PicksBuiltOnAnOlderVersion_StillCommit_WhenTheyStillFit() {
		(string id, string[] tokens) = await AtGrowthAsync();
		TableView seenByAnn = await CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", tokens[0] );
		string action = seenByAnn.Menu.Actions[0];

		TableView afterBo = await ActAsync( _http, id, tokens[1] ); // the game moves on while Ann is deciding
		afterBo.Version.ShouldBeGreaterThan( seenByAnn.Version );
		SubmitView done = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( seenByAnn.Version, action, [] ) );

		done.Outcome.ShouldBeOneOf( "Accepted", "Incomplete" ); // not a 409: the picks are matched again by their text on the newest game
		done.Table.Version.ShouldBeGreaterThanOrEqualTo( afterBo.Version );
	}

	[Fact]
	public async Task APickThatNoLongerFits_IsRejected_NothingChanges_AndSaysWhatTheOthersDidMeanwhile() {
		(string id, string[] tokens) = await AtGrowthAsync();
		TableView seenByAnn = await CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", tokens[0] );
		string action = seenByAnn.Menu.Actions.First( a => a.StartsWith( "Place Presence" ) );
		TableView afterBo = await ActAsync( _http, id, tokens[1] );

		SubmitView rejected = await CallAsync<SubmitView>( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( seenByAnn.Version, action, ["A land that is not there"] ) );

		rejected.Outcome.ShouldBe( "Rejected" );
		rejected.BadPick.ShouldBe( 0 );
		rejected.Why.ShouldNotBeNullOrEmpty();
		rejected.Table.Version.ShouldBe( afterBo.Version ); // nothing was applied
		// the other seat's commit since the version the picks were built on is reported, with what it logged
		rejected.Since.ShouldNotBeEmpty();
		rejected.Since.ShouldAllBe( c => seenByAnn.Version < c.Version && c.Seat == 1 );
	}

	[Fact]
	public async Task ASeatThatCannotActInTheStep_IsToldSo_NotLeftWithAnAction() {
		(string id, string[] tokens) = await StartedTableAsync();
		await CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", tokens[0] ); // Ann is done with the first step

		HttpResponseMessage response = await _http.SendAsync( Request( HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( 0, "Reclaim All", [] ) ) );
		SubmitView refused = ( await response.Content.ReadFromJsonAsync<SubmitView>() )!;

		refused.Outcome.ShouldBe( "Rejected" );
		refused.Why.ShouldNotBeNullOrEmpty();
		( await CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", tokens[0] ) ).Version.ShouldBe( refused.Table.Version );
	}

	[Fact]
	public async Task AServerThatRestarts_ContinuesTheTable_EvenForPicksBuiltBeforeTheRestart() {
		(string id, string[] tokens) = await AtGrowthAsync();
		TableView before = await CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", tokens[0] );
		string action = before.Menu.Actions.First( a => a.StartsWith( "Place Presence" ) );
		StepView step = await CallAsync<StepView>( HttpMethod.Post, $"/api/tables/{id}/step", tokens[0], new StepRequest( action, [] ) );
		step.Outcome.ShouldBe( "NeedsPick" );
		string land = step.Next!.Decision.Options[0].Id; // Ann has built the first pick of her action

		// the server restarts: a new server over the same games directory
		using var restarted = new SharedDirectoryFactory( factory.GamesDir );
		HttpClient http = restarted.CreateClient();

		TableView after = await CallAsync<TableView>( http, HttpMethod.Get, $"/api/tables/{id}", tokens[0] );
		after.Version.ShouldBe( before.Version );
		after.Game.Spirits[0].Hand.Select( c => c.Name ).ShouldBe( before.Game.Spirits[0].Hand.Select( c => c.Name ) );
		StepView again = await CallAsync<StepView>( http, HttpMethod.Post, $"/api/tables/{id}/step", tokens[0], new StepRequest( action, [land] ) );
		again.Outcome.ShouldBeOneOf( "Complete", "NeedsPick" ); // her pick still fits: the picks live in the browser, not in the server
		SubmitView done = await CallAsync<SubmitView>( http, HttpMethod.Post, $"/api/tables/{id}/submit", tokens[0], new SubmitRequest( before.Version, action, [land] ) );
		done.Outcome.ShouldBeOneOf( "Accepted", "Incomplete" );
		( await CallAsync<TableView>( http, HttpMethod.Get, $"/api/tables/{id}", tokens[1] ) ).Version.ShouldBeGreaterThan( before.Version ); // and the other seat sees it
	}

	// ---- the event stream ----

	/// <summary> An open event stream; reading is done by a background reader so waiting for an event can time out without breaking it. </summary>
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
				catch( Exception ) { /* closed */ }
				_events.Writer.TryComplete();
			} );
		}

		public async Task<long> NextAsync( double seconds = 10 ) {
			using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( seconds ) );
			return await _events.Reader.ReadAsync( timeout.Token );
		}

		/// <summary> Everything that arrives until nothing comes for a moment; the newest revision (0 if nothing). </summary>
		public async Task<long> SettleAsync() {
			long last = 0;
			try { while( true ) last = await NextAsync( seconds: 0.7 ); }
			catch( OperationCanceledException ) { return last; }
		}

		public void Dispose() { _response.Dispose(); _reader.Dispose(); }
	}

	async Task<Stream> OpenAsync( string id, string token ) {
		HttpResponseMessage response = await _http.SendAsync( Request( HttpMethod.Get, $"/api/tables/{id}/events", token ), HttpCompletionOption.ResponseHeadersRead );
		response.StatusCode.ShouldBe( HttpStatusCode.OK );
		return new Stream( response, new StreamReader( await response.Content.ReadAsStreamAsync() ) );
	}

	[Fact]
	public async Task EveryCommit_IsPushedToEverySeat_InOrder() {
		(string id, string[] tokens) = await AtGrowthAsync();
		using Stream ann = await OpenAsync( id, tokens[0] );
		using Stream bo = await OpenAsync( id, tokens[1] );
		long annSeen = await ann.SettleAsync();
		long boSeen = await bo.SettleAsync();

		for( int commit = 0; commit < 3; ++commit ) {
			string actor = tokens[commit % 2];
			TableView before = await CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", actor );
			if( before.Menu.Actions.Length == 0 ) break; // (nothing left for this seat in the step)
			await ActAsync( _http, id, actor );

			long annNow = await ann.NextAsync();
			long boNow = await bo.NextAsync();
			annNow.ShouldBeGreaterThan( annSeen, "Ann was not told of the commit" );
			boNow.ShouldBeGreaterThan( boSeen, "Bo was not told of the commit" );
			annSeen = Math.Max( annNow, await ann.SettleAsync() );
			boSeen = Math.Max( boNow, await bo.SettleAsync() );
			annSeen.ShouldBe( boSeen ); // both seats end up on the same revision
		}
	}

	[Fact]
	public async Task AStreamThatDropsAndComesBack_IsToldTheStateOnArrival_AndMissesNothing() {
		(string id, string[] tokens) = await AtGrowthAsync();
		long firstSeen;
		using( Stream ann = await OpenAsync( id, tokens[0] ) )
			firstSeen = await ann.SettleAsync(); // the connection drops (it is disposed)

		await ActAsync( _http, id, tokens[1] ); // a commit while Ann is disconnected

		using Stream reconnected = await OpenAsync( id, tokens[0] );
		long revision = await reconnected.NextAsync(); // told on arrival
		revision.ShouldBeGreaterThan( firstSeen ); // so the client fetches and has the commit
		TableView table = await CallAsync<TableView>( HttpMethod.Get, $"/api/tables/{id}", tokens[0] );
		table.Version.ShouldBeGreaterThan( 0 );
	}
}
