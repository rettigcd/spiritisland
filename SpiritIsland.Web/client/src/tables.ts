/**
 * The tables (multiplayer games) this browser has seats at, kept in localStorage: table id -> the seats held there, each with its secret token, its
 * number and the name used. The token is what proves the seat to the server, so losing it loses the seat.
 *
 * One browser can hold several seats at the same table (a person playing two spirits, one per tab). Which seat a tab plays is kept per tab in
 * sessionStorage, so two tabs of the same browser can play two different seats, and a refreshed tab goes back to its own.
 */
const KEY = 'si:tables';
const TAB_KEY = (tableId: string) => `si:tab-seat:${tableId}`;

export interface SeatHeld { token: string; seat: number; name: string; when: number }

function readAll(): Record<string, SeatHeld[]> {
  try {
    const text = localStorage.getItem(KEY);
    const all = text ? JSON.parse(text) as unknown : {};
    if (!all || typeof all !== 'object') return {};
    // (seats saved before a browser could hold several at one table are a single seat, not a list)
    return Object.fromEntries(Object.entries(all as Record<string, unknown>).map(([id, held]) => [id, Array.isArray(held) ? held as SeatHeld[] : [held as SeatHeld]]));
  } catch { return {}; }
}

function writeAll(all: Record<string, SeatHeld[]>) {
  try { localStorage.setItem(KEY, JSON.stringify(all)); } catch { /* the seats are lost when the page closes */ }
}

function tabToken(tableId: string): string | null {
  try { return sessionStorage.getItem(TAB_KEY(tableId)); } catch { return null; }
}

/** Every seat this browser holds at the table. */
export function seatsAt(tableId: string): SeatHeld[] { return readAll()[tableId] ?? []; }

/**
 * The seat this tab plays at the table: the one this tab chose (or took). Null when it has not chosen: a tab that opens a table where the browser holds a
 * seat asks whether to play it or take another, because another tab of the same browser may already be playing it.
 */
export function seatAt(tableId: string): SeatHeld | null {
  const chosen = tabToken(tableId);
  return chosen === null ? null : seatsAt(tableId).find(s => s.token === chosen) ?? null;
}

/** This tab plays that seat (one the browser holds). */
export function playSeatInThisTab(tableId: string, token: string) {
  try { sessionStorage.setItem(TAB_KEY(tableId), token); } catch { /* the tab asks again after a refresh */ }
  window.dispatchEvent(new Event(SEAT_CHANGED));
}

/** This tab stops playing its seat (the browser keeps it): the tab is asked which seat to play, or offered a free one. */
export function playNoSeatInThisTab(tableId: string) {
  try { sessionStorage.removeItem(TAB_KEY(tableId)); } catch { /* ignored */ }
  window.dispatchEvent(new Event(SEAT_CHANGED));
}

/** Raised on the window when the seat a tab plays changes, so the table screen shows the right one. */
export const SEAT_CHANGED = 'si:seat-changed';

/** Keeps a seat this browser has taken and plays it in this tab. */
export function holdSeat(tableId: string, held: Omit<SeatHeld, 'when'>) {
  const all = readAll();
  all[tableId] = [...(all[tableId] ?? []).filter(s => s.token !== held.token), { ...held, when: Date.now() }];
  writeAll(all);
  playSeatInThisTab(tableId, held.token);
}

/** The seat's number changed (the table was made smaller before the game started and the players closed up). */
export function moveSeat(tableId: string, token: string, seat: number) {
  const all = readAll();
  const held = all[tableId]?.find(s => s.token === token);
  if (!held || held.seat === seat) return;
  held.seat = seat;
  writeAll(all);
}

/** Forgets a seat (its token no longer works, or the player left it); with no token, the seat this tab plays. */
export function forgetSeat(tableId: string, token?: string) {
  const all = readAll();
  const gone = token ?? seatAt(tableId)?.token;
  all[tableId] = (all[tableId] ?? []).filter(s => s.token !== gone);
  if (all[tableId]!.length === 0) delete all[tableId];
  writeAll(all);
  if (gone !== undefined && gone === tabToken(tableId)) playNoSeatInThisTab(tableId); // (forgetting another of this browser's seats leaves this tab's alone)
}

/** The seats held here, newest first: one line for each seat (a table where the browser holds two seats is listed twice). */
export function tablesHeld(): { id: string; held: SeatHeld }[] {
  return Object.entries(readAll()).flatMap(([id, seats]) => seats.map(held => ({ id, held }))).sort((a, b) => b.held.when - a.held.when);
}

// ---- the address of a table: #/table/<id> ----

const PREFIX = '#/table/';

/**
 * The table in an address, and the seat token if it carries one (#/table/<id>/seat/<token>: a link that gives a seat to whoever opens it). The token
 * is in the part of the address after the #, which a browser never sends to a server.
 */
export function parseTableHash(hash: string): { id: string; token: string | null; claim: string | null } | null {
  if (!hash.startsWith(PREFIX)) return null;
  const [id, kind, code] = hash.slice(PREFIX.length).split('/');
  if (!id) return null;
  const value = code ? decodeURIComponent(code) : null;
  return { id: decodeURIComponent(id), token: kind === 'seat' ? value : null, claim: kind === 'claim' ? value : null };
}

export function tableIdFromHash(hash: string): string | null { return parseTableHash(hash)?.id ?? null; }

/** A link that gives the seat to whoever opens it: for playing the same seat on another device. */
export function seatLink(tableId: string, token: string): string {
  return `${location.origin}${location.pathname}${PREFIX}${encodeURIComponent(tableId)}/seat/${encodeURIComponent(token)}`;
}

/** A link that lets whoever opens it take a vacant seat (once): for a replacement player. */
export function claimLink(tableId: string, code: string): string {
  return `${location.origin}${location.pathname}${PREFIX}${encodeURIComponent(tableId)}/claim/${encodeURIComponent(code)}`;
}

/** Shows the table's address without the seat token (so it is not left in the address bar or shared by accident). */
export function hideSeatToken(tableId: string) {
  history.replaceState(null, document.title, `${location.pathname}${location.search}${PREFIX}${encodeURIComponent(tableId)}`);
}

export function tableLink(tableId: string): string { return `${location.origin}${location.pathname}${PREFIX}${encodeURIComponent(tableId)}`; }

/** Opens the table in this tab; with a token, this tab plays that seat (one the browser holds). */
export function openTable(tableId: string, token?: string) {
  if (token !== undefined) playSeatInThisTab(tableId, token);
  location.hash = PREFIX + encodeURIComponent(tableId);
}

export function leaveTableScreen() {
  history.pushState('', document.title, location.pathname + location.search);
  window.dispatchEvent(new HashChangeEvent('hashchange'));
}
