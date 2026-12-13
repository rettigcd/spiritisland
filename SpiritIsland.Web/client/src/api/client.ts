import createClient from 'openapi-fetch';
import { ACCESS_HEADER, accessNeeded, forgetToken, savedToken } from './access';
import type { paths } from './types';
import type { CreatedLobbyView, HandOverView, StepView, SubmitView, TableView, GameSummary, JoinedView, LobbySettings, LobbyView, NewGameRequest, OracleResponse, SetupOptions, StaticView } from './model';

const http = createClient<paths>({ baseUrl: '' });

// Every call carries the saved access token. A call the server turns down for it (401) clears the saved token and tells the app to ask again.
http.use({
  onRequest({ request }) {
    const token = savedToken();
    if (token) request.headers.set(ACCESS_HEADER, token);
    return request;
  },
  onResponse({ response }) {
    if (response.status === 401) {
      const hadToken = savedToken() !== null; // a token was sent and was wrong, as opposed to none saved yet
      forgetToken();
      accessNeeded(hadToken);
    }
    return undefined;
  },
});

/** Pulls the server's { error } message out of a failed response, whatever shape came back. */
function messageOf(error: unknown, fallback: string): string {
  const text = (error as { error?: unknown } | undefined)?.error;
  return typeof text === 'string' && text.length > 0 ? text : fallback;
}

/** Runs a call, turning a network failure into a message instead of an exception. */
async function attempt<T>(call: () => Promise<T>): Promise<T | { networkError: string }> {
  try {
    return await call();
  } catch (e) {
    return { networkError: e instanceof Error ? e.message : String(e) };
  }
}

export type Loaded<T> = { ok: true; value: T } | { ok: false; message: string };

export async function getSetupOptions(): Promise<Loaded<SetupOptions>> {
  const r = await attempt(() => http.GET('/api/options'));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not load the setup options.') };
}

export async function listGames(): Promise<Loaded<GameSummary[]>> {
  const r = await attempt(() => http.GET('/api/games'));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not list the games.') };
}

export async function createGame(request: NewGameRequest): Promise<Loaded<OracleResponse>> {
  const r = await attempt(() => http.POST('/api/games', { body: request }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not start the game.') };
}

export async function getStaticView(gameId: string): Promise<Loaded<StaticView>> {
  const r = await attempt(() => http.GET('/api/games/{id}/static', { params: { path: { id: gameId } } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not load the board.') };
}

/**
 * What a decide call came to.
 *  - ok: the picks were accepted; response is where the game is now.
 *  - stale: the checkpoint the client built on is out of date (another tab moved the game on); response is where the
 *    game really is, with no picks pending.
 *  - rejected: a pick is not one of the options (400) or the game is gone (404).
 *  - failed: the server or the network failed (500, no connection).
 */
export type DecideResult =
  | { kind: 'ok'; response: OracleResponse }
  | { kind: 'stale'; response: OracleResponse }
  | { kind: 'rejected'; message: string }
  | { kind: 'failed'; message: string };

export async function decide(gameId: string, checkpointVersion: number, picks: string[]): Promise<DecideResult> {
  const r = await attempt(() => http.POST('/api/games/{id}/decide', {
    params: { path: { id: gameId } },
    body: { checkpointVersion, picks },
  }));
  if ('networkError' in r) return { kind: 'failed', message: r.networkError };

  const status = r.response.status;
  if (r.data) return { kind: 'ok', response: r.data };
  if (status === 409) return { kind: 'stale', response: r.error as OracleResponse };
  const message = messageOf(r.error, r.response.statusText || `Request failed (${status}).`);
  return status === 400 || status === 404 ? { kind: 'rejected', message } : { kind: 'failed', message };
}

/** Goes back to the start of the previous action. Answered like `decide`: ok is where the game is now, stale is where it really is. */
export async function rewindGame(gameId: string, checkpointVersion: number): Promise<DecideResult> {
  const r = await attempt(() => http.POST('/api/games/{id}/rewind', {
    params: { path: { id: gameId } },
    body: { checkpointVersion },
  }));
  if ('networkError' in r) return { kind: 'failed', message: r.networkError };

  const status = r.response.status;
  if (r.data) return { kind: 'ok', response: r.data };
  if (status === 409) return { kind: 'stale', response: r.error as OracleResponse };
  const message = messageOf(r.error, r.response.statusText || `Request failed (${status}).`);
  return status === 400 || status === 404 ? { kind: 'rejected', message } : { kind: 'failed', message };
}

// ---- multiplayer lobby: a seat is identified by its secret token ----

const SEAT_HEADER = 'X-Seat-Token';
const seatHeaders = (token: string | null): Record<string, string> => (token ? { [SEAT_HEADER]: token } : {});

export async function createLobby(name: string, settings: LobbySettings): Promise<Loaded<CreatedLobbyView>> {
  const r = await attempt(() => http.POST('/api/lobbies', { body: { name, settings } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not make the table.') };
}

/** The lobby as the holder of `token` sees it (anybody, when null). */
export async function getLobby(id: string, token: string | null): Promise<Loaded<LobbyView>> {
  const r = await attempt(() => http.GET('/api/lobbies/{id}', { params: { path: { id } }, headers: seatHeaders(token) }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not find that table.') };
}

export async function joinLobby(id: string, name: string): Promise<Loaded<JoinedView>> {
  const r = await attempt(() => http.POST('/api/lobbies/{id}/join', { params: { path: { id } }, body: { name } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not join the table.') };
}

export async function leaveLobby(id: string, token: string): Promise<Loaded<null>> {
  const r = await attempt(() => http.POST('/api/lobbies/{id}/leave', { params: { path: { id } }, headers: seatHeaders(token) }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.response.ok ? { ok: true, value: null } : { ok: false, message: messageOf(r.error, 'Could not leave the table.') };
}

export async function chooseLobbySpirit(id: string, token: string, spirit: string | null, aspects: string[] = []): Promise<Loaded<LobbyView>> {
  const r = await attempt(() => http.PUT('/api/lobbies/{id}/spirit', {
    params: { path: { id } }, headers: seatHeaders(token), body: { spirit, aspects },
  }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not choose that spirit.') };
}

export async function changeLobbySettings(id: string, token: string, settings: LobbySettings): Promise<Loaded<LobbyView>> {
  const r = await attempt(() => http.PUT('/api/lobbies/{id}/settings', { params: { path: { id } }, headers: seatHeaders(token), body: settings }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not change the settings.') };
}

export async function startLobby(id: string, token: string): Promise<Loaded<{ gameId: string }>> {
  const r = await attempt(() => http.POST('/api/lobbies/{id}/start', { params: { path: { id } }, headers: seatHeaders(token) }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not start the game.') };
}

// ---- a started table: what a seat sees and does ----

export async function getTable(id: string, token: string): Promise<Loaded<TableView>> {
  const r = await attempt(() => http.GET('/api/tables/{id}', { params: { path: { id } }, headers: seatHeaders(token) }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not load the table.') };
}

export async function getTableStatic(id: string, token: string): Promise<Loaded<StaticView>> {
  const r = await attempt(() => http.GET('/api/tables/{id}/static', { params: { path: { id } }, headers: seatHeaders(token) }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not load the board.') };
}

/** What the picks so far need next. Nothing is applied. */
export async function stepTable(id: string, token: string, action: string, picks: string[], target: string | null = null): Promise<Loaded<StepView>> {
  const r = await attempt(() => http.POST('/api/tables/{id}/step', { params: { path: { id } }, headers: seatHeaders(token), body: { action, picks, target } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not check that action.') };
}

export async function submitTable(id: string, token: string, version: number, action: string, picks: string[], target: string | null = null): Promise<Loaded<SubmitView>> {
  const r = await attempt(() => http.POST('/api/tables/{id}/submit', { params: { path: { id } }, headers: seatHeaders(token), body: { version, action, picks, target } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not do that action.') };
}

export async function answerTable(id: string, token: string, questionId: number, option: string): Promise<Loaded<TableView>> {
  const r = await attempt(() => http.POST('/api/tables/{id}/answer', { params: { path: { id } }, headers: seatHeaders(token), body: { questionId, option } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not answer that question.') };
}

/** Gives up a seat so somebody else can take it: your own (you are leaving), or another's once its player has been away long enough. */
export async function handOverSeat(id: string, token: string, seat: number): Promise<Loaded<HandOverView>> {
  const r = await attempt(() => http.POST('/api/tables/{id}/handover', { params: { path: { id } }, headers: seatHeaders(token), body: { seat } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not hand the seat over.') };
}

/** Takes a vacant seat with the code from a claim link. */
export async function claimSeat(id: string, code: string, name: string): Promise<Loaded<JoinedView>> {
  const r = await attempt(() => http.POST('/api/tables/{id}/claim', { params: { path: { id } }, body: { code, name } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not take that seat.') };
}

/** What choosing a board came to. `freeBoards` is set when another seat took the board first: choose again from those. */
export type BoardChoice = { ok: true; value: LobbyView } | { ok: false; message: string; freeBoards?: string[] };

/** Chooses this seat's board. Nothing is held while a player is choosing, so the board can have been taken in the meantime. */
export async function chooseLobbyBoard(id: string, token: string, board: string | null): Promise<BoardChoice> {
  const r = await attempt(() => http.PUT('/api/lobbies/{id}/board', { params: { path: { id } }, headers: seatHeaders(token), body: { board } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  if (r.data) return { ok: true, value: r.data };
  const free = (r.error as { freeBoards?: unknown } | undefined)?.freeBoards;
  return { ok: false, message: messageOf(r.error, 'Could not choose that board.'), freeBoards: Array.isArray(free) ? free as string[] : undefined };
}

/** The creator takes a player off the table (before the game starts): their seat is free again. */
export async function removeLobbyPlayer(id: string, token: string, seat: number): Promise<Loaded<LobbyView>> {
  const r = await attempt(() => http.POST('/api/lobbies/{id}/remove', { params: { path: { id } }, headers: seatHeaders(token), body: { seat } }));
  if ('networkError' in r) return { ok: false, message: r.networkError };
  return r.data ? { ok: true, value: r.data } : { ok: false, message: messageOf(r.error, 'Could not remove that player.') };
}
