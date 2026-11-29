import { useEffect, useState } from 'preact/hooks';
import { changeLobbySettings, chooseLobbySpirit, getLobby, getSetupOptions, joinLobby, leaveLobby, startLobby } from './api/client';
import type { Loaded } from './api/client';
import type { LobbyView, SetupOptions } from './api/model';
import { watchChanges } from './api/events';
import { TablePlay } from './TablePlay';
import { claimSeat } from './api/client';
import { forgetSeat, hideSeatToken, holdSeat, leaveTableScreen, parseTableHash, playNoSeatInThisTab, playSeatInThisTab, SEAT_CHANGED, seatAt, seatLink, seatsAt, tableLink } from './tables';

const SAFETY_POLL_MS = 30000; // the stream says when something changed; this only repairs a change that was somehow missed
const RANDOM = 'Random';
const DEFAULT_BOARDS = ['A', 'B', 'C', 'D']; // seat n gets the nth board unless the creator chooses

/**
 * A table before its game starts: who has joined, which spirits are picked, and (for the creator) the settings and Start. Anybody with the link
 * can take a free seat. It refreshes when the server says the table changed (an event stream), and once in a while anyway.
 */
export function TableScreen({ tableId }: { tableId: string }) {
  const [lobby, setLobby] = useState<LobbyView | null>(null);
  const [options, setOptions] = useState<SetupOptions | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [name, setName] = useState('');
  const [copied, setCopied] = useState(false);
  const [, setSeatChanged] = useState(0); // re-read the held seat after joining or leaving
  const held = seatAt(tableId); // the seat this tab plays
  const allHeld = seatsAt(tableId); // every seat this browser holds here (one per tab, when a person plays several spirits)

  const refresh = async () => {
    const r = await getLobby(tableId, seatAt(tableId)?.token ?? null);
    if (r.ok) { setLobby(r.value); setError(null); } else setError(r.message);
  };
  useEffect(() => {
    // A seat link (#/table/<id>/seat/<token>) gives this browser the seat: keep its token, then show the plain address.
    const fromLink = parseTableHash(location.hash);
    if (fromLink?.token) {
      void getLobby(tableId, fromLink.token).then(r => {
        const seat = r.ok ? r.value.yourSeat : null;
        if (r.ok && seat !== null && seat !== undefined) {
          holdSeat(tableId, { token: fromLink.token!, seat, name: r.value.seats[seat]?.name ?? '' });
          setSeatChanged(n => n + 1);
        } else setError('This seat link does not work (the seat may have been handed over).');
        hideSeatToken(tableId);
        void refresh();
      });
    } else void refresh();
    getSetupOptions().then(r => { if (r.ok) setOptions(r.value); });
    const stop = watchChanges(`/api/lobbies/${encodeURIComponent(tableId)}/events`, {}, () => void refresh());
    const timer = setInterval(() => void refresh(), SAFETY_POLL_MS);
    const onSeat = () => { setSeatChanged(n => n + 1); void refresh(); };
    window.addEventListener(SEAT_CHANGED, onSeat);
    return () => { stop(); clearInterval(timer); window.removeEventListener(SEAT_CHANGED, onSeat); };
  }, [tableId]);

  /** Runs a change, then shows the answer (or what went wrong). */
  const act = async <T,>(call: () => Promise<Loaded<T>>, then?: (value: T) => void) => {
    setBusy(true);
    const r = await call();
    setBusy(false);
    if (r.ok) { setError(null); then?.(r.value); setSeatChanged(n => n + 1); void refresh(); } else setError(r.message);
  };

  // The game has begun: a player with a seat plays it (the lobby has the same id as the table).
  if (lobby?.started && held) return <TablePlay key={held.token} tableId={tableId} token={held.token} />;

  // A claim link (#/table/<id>/claim/<code>) offers a seat that its player handed over.
  const claimCode = parseTableHash(location.hash)?.claim;
  if (claimCode && !held) {
    return (
      <main class="lobby">
        <h1>Take over a seat</h1>
        {error && <p class="error" role="alert">{error}</p>}
        <form class="panel" onSubmit={e => {
          e.preventDefault();
          void act(() => claimSeat(tableId, claimCode, name), j => { holdSeat(tableId, { token: j.token, seat: j.seat, name: name.trim() }); hideSeatToken(tableId); });
        }}>
          <p class="muted">A player handed their seat over. Take it, and the game carries on exactly as they left it.</p>
          <label>Your name
            <input type="text" value={name} maxLength={30} required onInput={e => setName(e.currentTarget.value)} />
          </label>
          <button type="submit" disabled={busy || name.trim() === ''}>Take the seat</button>
        </form>
        <button type="button" onClick={leaveTableScreen}>Back to the start</button>
      </main>
    );
  }

  // This browser holds several seats here and this tab has not chosen one: which does it play? (or it can take another free seat below)
  const chooser = !held && allHeld.length > 0 && !parseTableHash(location.hash)?.claim ? (
    <section class="panel">
      <h2>{allHeld.length === 1 ? 'Play your seat in this tab?' : 'Which of your seats does this tab play?'}</h2>
      <p class="muted">Each tab plays one seat, so one person can play several spirits in several tabs.{lobby && !lobby.started && lobby.seats.some(x => !x.claimed) ? ' Or take a free seat below.' : ''}</p>
      <ul class="options">
        {allHeld.map(s => (
          <li key={s.seat}><button type="button" onClick={() => playSeatInThisTab(tableId, s.seat)}>
            {s.name}{lobby?.seats[s.seat]?.spirit ? ` - ${lobby.seats[s.seat]!.spirit}` : ''} <span class="muted">(seat {s.seat + 1})</span>
          </button></li>
        ))}
      </ul>
    </section>
  ) : null;
  if (chooser && lobby?.started) return <main class="lobby"><h1>Table <span class="muted">{tableId}</span></h1>{chooser}<button type="button" onClick={leaveTableScreen}>Back to the start</button></main>;

  if (!lobby) return <main class="lobby"><p class={error ? 'error' : 'muted'}>{error ?? 'Loading the table...'}</p><button type="button" onClick={leaveTableScreen}>Back</button></main>;

  const mine = lobby.yourSeat;
  const isCreator = mine === 0;
  const taken = new Set(lobby.seats.map(s => s.spirit).filter((s): s is string => !!s));
  const free = lobby.seats.some(s => !s.claimed);
  const settings = lobby.settings;
  const levels = settings.adversary ? options?.adversaries[settings.adversary] ?? [] : [];
  const myChoice = mine === null ? undefined : lobby.seats[mine]?.spirit;

  const copyLink = async () => {
    try { await navigator.clipboard.writeText(tableLink(tableId)); setCopied(true); setTimeout(() => setCopied(false), 2000); }
    catch { window.prompt('Copy this link:', tableLink(tableId)); }
  };
  const change = (patch: Partial<typeof settings>) => {
    if (held) void act(() => changeLobbySettings(tableId, held.token, { ...settings, ...patch }));
  };

  return (
    <main class="lobby">
      <h1>Table <span class="muted">{tableId}</span></h1>
      {error && <p class="error" role="alert">{error}</p>}

      <section class="panel">
        <h2>Invite</h2>
        <p class="muted">Anybody with this link can take a free seat.</p>
        <p><input type="text" readOnly value={tableLink(tableId)} onFocus={e => e.currentTarget.select()} style="width:100%" /></p>
        <button type="button" onClick={() => void copyLink()}>{copied ? 'Copied' : 'Copy link'}</button>
      </section>

      {held && (
        <section class="panel">
          <h2>Your seat on another device</h2>
          <p class="muted">Open this link on the other device to play your seat there. Anyone who has it can play your seat, so keep it private.</p>
          <button type="button" onClick={() => void navigator.clipboard.writeText(seatLink(tableId, held.token)).then(() => setCopied(true), () => window.prompt('Copy this link:', seatLink(tableId, held.token)))}>Copy my seat link</button>
        </section>
      )}

      {chooser}

      <section class="panel">
        <h2>Seats ({lobby.seats.length})</h2>
        <ol class="seats">
          {lobby.seats.map((s, i) => (
            <li key={i}>
              {s.claimed ? <b>{s.name}</b> : <span class="muted">(free)</span>}
              {i === mine && ' (you)'}{i !== mine && allHeld.some(h => h.seat === i) && ' (yours, in another tab)'}{i === 0 && ' - creator'}
              {s.spirit && <span> - {s.spirit}</span>}
              {s.claimed && !s.spirit && <span class="muted"> - no spirit yet</span>}
            </li>
          ))}
        </ol>
      </section>

      {mine === null && !lobby.started && free && (
        <form class="panel" onSubmit={e => {
          e.preventDefault();
          void act(() => joinLobby(tableId, name), j => holdSeat(tableId, { token: j.token, seat: j.seat, name: name.trim() }));
        }}>
          <h2>Take a seat</h2>
          <label>Your name
            <input type="text" value={name} maxLength={30} required onInput={e => setName(e.currentTarget.value)} />
          </label>
          <button type="submit" disabled={busy || name.trim() === ''}>Join</button>
        </form>
      )}
      {mine === null && !lobby.started && !free && <p class="muted">The table is full.</p>}
      {mine !== null && !lobby.started && (free || 1 < allHeld.length) && (
        <p class="muted">Playing more than one spirit? Open this table in another tab, or <button type="button" onClick={() => playNoSeatInThisTab(tableId)}>use this tab for another seat</button>.</p>
      )}

      {mine !== null && !lobby.started && held && (
        <section class="panel">
          <h2>Your spirit</h2>
          <label>Spirit
            <select value={myChoice ?? ''} disabled={busy}
              onChange={e => void act(() => chooseLobbySpirit(tableId, held.token, e.currentTarget.value || null))}>
              <option value="">(choose a spirit)</option>
              <option value={RANDOM}>Random</option>
              {(options?.spirits ?? []).map(s => {
                const takenByOther = taken.has(s) && myChoice !== s;
                return <option key={s} value={s} disabled={takenByOther}>{s}{takenByOther ? ' (taken)' : ''}</option>;
              })}
            </select>
          </label>
          {myChoice && options?.aspects[myChoice] && (
            <label>Aspect
              <select value={lobby.seats[mine]?.aspect ?? ''} disabled={busy}
                onChange={e => void act(() => chooseLobbySpirit(tableId, held.token, myChoice, e.currentTarget.value || null))}>
                <option value="">(none)</option>
                {options.aspects[myChoice]?.map(a => <option key={a} value={a}>{a}</option>)}
              </select>
            </label>
          )}
          {!isCreator && <button type="button" disabled={busy}
            onClick={() => void act(() => leaveLobby(tableId, held.token), () => { forgetSeat(tableId, held.token); leaveTableScreen(); })}>Leave the table</button>}
        </section>
      )}

      {isCreator && !lobby.started && (
        <section class="panel">
          <h2>Settings</h2>
          <label>Players
            <select value={settings.seats} disabled={busy} onChange={e => change({ seats: Number(e.currentTarget.value) })}>
              {[2, 3, 4].map(n => <option key={n} value={n}>{n}</option>)}
            </select>
          </label>
          <label>Adversary
            <select value={settings.adversary ?? ''} disabled={busy} onChange={e => change({ adversary: e.currentTarget.value || null, adversaryLevel: 0 })}>
              <option value="">(none)</option>
              {Object.keys(options?.adversaries ?? {}).map(a => <option key={a} value={a}>{a}</option>)}
            </select>
          </label>
          {settings.adversary && (
            <label>Level
              <select value={settings.adversaryLevel ?? 0} disabled={busy} onChange={e => change({ adversaryLevel: Number(e.currentTarget.value) })}>
                {levels.map(l => <option key={l} value={l}>{l}</option>)}
              </select>
            </label>
          )}
          <label>Seed (blank for a random game)
            <input type="number" value={settings.seed ?? ''} disabled={busy}
              onChange={e => { const v = e.currentTarget.value.trim(); change({ seed: v === '' || !Number.isInteger(Number(v)) ? null : Number(v) }); }} />
          </label>
          <label class="check"><input type="checkbox" checked={settings.commandTheBeasts ?? false} disabled={busy}
            onChange={e => change({ commandTheBeasts: e.currentTarget.checked })} /> Command the Beasts</label>
          <label class="check"><input type="checkbox" checked={settings.randomBoards ?? false} disabled={busy}
            onChange={e => change({ randomBoards: e.currentTarget.checked })} /> Random boards (drawn when the game starts)</label>
          {!settings.randomBoards && lobby.seats.map((s, i) => (
            <label key={i}>Board for {s.claimed ? s.name : `seat ${i + 1}`}
              <select value={settings.boards?.[i] ?? DEFAULT_BOARDS[i]} disabled={busy}
                onChange={e => change({ boards: lobby.seats.map((_, k) => k === i ? e.currentTarget.value : settings.boards?.[k] ?? DEFAULT_BOARDS[k] ?? '') })}>
                {(options?.boards ?? []).map(board => <option key={board} value={board}>{board}</option>)}
              </select>
            </label>
          ))}
          <button type="button" disabled={busy || !lobby.ready} onClick={() => held && void act(() => startLobby(tableId, held.token))}>
            {lobby.ready ? 'Start the game' : 'Waiting for every seat to have a player and a spirit'}
          </button>
        </section>
      )}
      {!isCreator && mine !== null && !lobby.started && <p class="muted">The creator starts the game when everybody has a spirit.</p>}

      {lobby.started && (
        <section class="panel">
          <h2>The game has started</h2>
          <p class="muted">All the seats are taken, so there is nothing to watch from here.</p>
        </section>
      )}

      <button type="button" onClick={leaveTableScreen}>Back to the start</button>
    </main>
  );
}
