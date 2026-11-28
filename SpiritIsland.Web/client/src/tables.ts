/**
 * The tables (multiplayer games) this browser has a seat at, kept in localStorage: id -> the seat's secret token, its number and the name used.
 * The token is what proves the seat to the server, so losing it loses the seat (until rejoining with it from another device is built).
 */
const KEY = 'si:tables';

export interface SeatHeld { token: string; seat: number; name: string; when: number }

function readAll(): Record<string, SeatHeld> {
  try {
    const text = localStorage.getItem(KEY);
    const all = text ? JSON.parse(text) as unknown : {};
    return all && typeof all === 'object' ? all as Record<string, SeatHeld> : {};
  } catch { return {}; }
}

export function seatAt(tableId: string): SeatHeld | null { return readAll()[tableId] ?? null; }

export function holdSeat(tableId: string, held: Omit<SeatHeld, 'when'>) {
  const all = readAll();
  all[tableId] = { ...held, when: Date.now() };
  try { localStorage.setItem(KEY, JSON.stringify(all)); } catch { /* the seat is lost when the page closes */ }
}

export function forgetSeat(tableId: string) {
  const all = readAll();
  delete all[tableId];
  try { localStorage.setItem(KEY, JSON.stringify(all)); } catch { /* ignored */ }
}

/** The tables held here, newest first. */
export function tablesHeld(): { id: string; held: SeatHeld }[] {
  return Object.entries(readAll()).map(([id, held]) => ({ id, held })).sort((a, b) => b.held.when - a.held.when);
}

// ---- the address of a table: #/table/<id> ----

const PREFIX = '#/table/';

export function tableIdFromHash(hash: string): string | null {
  return hash.startsWith(PREFIX) && hash.length > PREFIX.length ? decodeURIComponent(hash.slice(PREFIX.length)) : null;
}

export function tableLink(tableId: string): string { return `${location.origin}${location.pathname}${PREFIX}${encodeURIComponent(tableId)}`; }

export function openTable(tableId: string) { location.hash = PREFIX + encodeURIComponent(tableId); }

export function leaveTableScreen() {
  history.pushState('', document.title, location.pathname + location.search);
  window.dispatchEvent(new HashChangeEvent('hashchange'));
}
