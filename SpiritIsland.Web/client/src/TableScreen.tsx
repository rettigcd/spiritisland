import { useEffect, useRef, useState } from 'preact/hooks';
import { changeLobbySettings, chooseLobbyBoard, chooseLobbySpirit, removeLobbyPlayer, getLobby, getSetupOptions, joinLobby, leaveLobby, startLobby } from './api/client';
import type { Loaded } from './api/client';
import type { LobbyView, SetupOptions } from './api/model';
import { watchChanges } from './api/events';
import { badgeUrl } from './images';
import { TablePlay } from './TablePlay';
import { AdversaryRules, flagUrl } from './adversary';
import { SpiritPicker } from './SpiritPicker';
import { recentSpirits } from './recent';
import { claimSeat } from './api/client';
import { forgetSeat, hideSeatToken, holdSeat, leaveTableScreen, moveSeat, parseTableHash, playSeatInThisTab, SEAT_CHANGED, seatAt, seatLink, seatsAt, tableLink } from './tables';

const SAFETY_POLL_MS = 30000; // the stream says when something changed; this only repairs a change that was somehow missed
const RANDOM = 'Random';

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
  const [inviteCopied, setInviteCopied] = useState<number | null>(null); // the free seat line whose invite button was pressed
  const [seatLinkCopied, setSeatLinkCopied] = useState(false);
  const latestRefresh = useRef(0); // refreshes overlap: only the one started last says what the screen shows
  const leaving = useRef(false); // this player is leaving: losing the seat is then no news to them
  const [removed, setRemoved] = useState(false); // the creator took this tab's player off the table
  const [boardTaken, setBoardTaken] = useState<{ message: string; free: string[] } | null>(null); // another seat got the board this player asked for
  const [, setSeatChanged] = useState(0); // re-read the held seat after joining or leaving
  const held = seatAt(tableId); // the seat this tab plays
  const allHeld = seatsAt(tableId); // every seat this browser holds here (one per tab, when a person plays several spirits)

  const refresh = async () => {
    const turn = ++latestRefresh.current;
    const token = seatAt(tableId)?.token ?? null;
    const r = await getLobby(tableId, token);
    if (turn !== latestRefresh.current) return;
    if (!r.ok) { setError(r.message); return; }
    // Before the game starts the creator can remove a player, or make the table smaller (which moves players to lower numbers): keep the
    // seats this browser holds in step with what the server says about each of their tokens.
    if (!r.value.started && !leaving.current) {
      for (const h of seatsAt(tableId)) {
        const seen = h.token === token ? r : await getLobby(tableId, h.token);
        if (!seen.ok) continue;
        if (seen.value.yourSeat === null || seen.value.yourSeat === undefined) {
          if (h.token === token) setRemoved(true);
          forgetSeat(tableId, h.token);
        } else moveSeat(tableId, h.token, seen.value.yourSeat);
      }
    }
    if (turn !== latestRefresh.current) return; // a newer refresh started meanwhile (this tab joined, say): its answer is the one to show
    setLobby(r.value);
    setError(null);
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
          <li key={s.seat}><button type="button" onClick={() => playSeatInThisTab(tableId, s.token)}>
            {s.name}{lobby?.seats[s.seat]?.spirit ? ` - ${lobby.seats[s.seat]!.spirit}` : ''} <span class="muted">(seat {s.seat + 1})</span>
          </button></li>
        ))}
      </ul>
    </section>
  ) : null;
  if (chooser && lobby?.started) return <main class="lobby"><h1>Table <span class="muted">{tableId}</span></h1>{chooser}<button type="button" onClick={leaveTableScreen}>Back to the start</button></main>;

  // The board can be taken between looking and choosing: the server then refuses, and the player picks again from what is free.
  const chooseBoard = async (board: string | null) => {
    if (!held) return;
    setBusy(true);
    const r = await chooseLobbyBoard(tableId, held.token, board);
    setBusy(false);
    setBoardTaken(!r.ok && r.freeBoards ? { message: r.message, free: r.freeBoards } : null);
    setError(!r.ok && !r.freeBoards ? r.message : null);
    void refresh();
  };

  if (!lobby) return <main class="lobby"><p class={error ? 'error' : 'muted'}>{error ?? 'Loading the table...'}</p><button type="button" onClick={leaveTableScreen}>Back</button></main>;

  const mine = lobby.yourSeat;
  const isCreator = mine === 0;
  const taken = new Set(lobby.seats.map(s => s.spirit).filter((s): s is string => !!s));
  const free = lobby.seats.some(s => !s.claimed);
  const settings = lobby.settings;
  const levels = settings.adversary ? options?.adversaries[settings.adversary] ?? [] : [];
  const adversaryInfo = settings.adversary ? options?.adversaryInfo[settings.adversary] : undefined;
  const levelTitle = (l: number) => adversaryInfo?.levels.find(x => x.level === l)?.title;
  // the adversary's rules at the level chosen: for everybody, since they are about to play it
  const rules = settings.adversary && adversaryInfo && (
    <div class="setup-rules" aria-label={`${settings.adversary}'s rules at level ${settings.adversaryLevel ?? 0}`}>
      <img class="setup-flag" src={flagUrl(settings.adversary)} alt="" />
      <AdversaryRules lossCondition={adversaryInfo.lossCondition} levels={adversaryInfo.levels} upTo={settings.adversaryLevel ?? 0} />
    </div>
  );
  const myChoice = mine === null ? undefined : lobby.seats[mine]?.spirit;
  const myBoardChoice = mine === null ? undefined : lobby.seats[mine]?.board;
  const takenBoards = new Set(lobby.seats.filter((_, i) => i !== mine).map(s => s.board).filter((x): x is string => !!x && x !== RANDOM));

  // The table's own link: whoever opens it can take a free seat. Offered on each free seat's line.
  const copyInvite = async (line: number) => {
    const link = tableLink(tableId);
    try { await navigator.clipboard.writeText(link); setInviteCopied(line); setTimeout(() => setInviteCopied(null), 2000); }
    catch { window.prompt('Copy this link:', link); }
  };
  // A link that gives whoever opens it this seat: how a player carries on, on a phone say.
  const copySeatLink = async () => {
    if (!held) return;
    const link = seatLink(tableId, held.token);
    try { await navigator.clipboard.writeText(link); setSeatLinkCopied(true); setTimeout(() => setSeatLinkCopied(false), 2000); }
    catch { window.prompt('Copy this link:', link); }
  };
  const change = (patch: Partial<typeof settings>) => {
    if (held) void act(() => changeLobbySettings(tableId, held.token, { ...settings, ...patch }));
  };

  return (
    <main class="lobby">
      <h1>Table <span class="muted">{tableId}</span></h1>
      {error && <p class="error" role="alert">{error}</p>}

      {removed && mine === null && <p class="error" role="alert">The creator removed you from this table.</p>}

      {chooser}

      {/* the settings (the creator's to change) and the seats */}
      <section class="panel settings">
        <h2>Settings</h2>
        {/* everybody but the creator sees what the game will be, with nothing to change */}
        {!(isCreator && !lobby.started) && (
          <dl class="settings-shown">
            <dt>Adversary</dt>
            <dd>{settings.adversary ? `${settings.adversary}, level ${settings.adversaryLevel ?? 0}${levelTitle(settings.adversaryLevel ?? 0) ? ` (${levelTitle(settings.adversaryLevel ?? 0)})` : ''}` : '(none)'}</dd>
            <dt>Command the Beasts</dt>
            <dd>{settings.commandTheBeasts ? 'Yes' : 'No'}</dd>
            <dt>Seed</dt>
            <dd>{settings.seed ?? 'random'}</dd>
          </dl>
        )}
        {!(isCreator && !lobby.started) && !lobby.started && rules}
        {isCreator && !lobby.started && (
          <>
            <label>Adversary
              <select value={settings.adversary ?? ''} disabled={busy} onChange={e => change({ adversary: e.currentTarget.value || null, adversaryLevel: 0 })}>
                <option value="">(none)</option>
                {Object.keys(options?.adversaries ?? {}).map(a => <option key={a} value={a}>{a}</option>)}
              </select>
            </label>
            {settings.adversary && (
              <label>Level
                <select value={settings.adversaryLevel ?? 0} disabled={busy} onChange={e => change({ adversaryLevel: Number(e.currentTarget.value) })}>
                  {levels.map(l => <option key={l} value={l}>{l}{levelTitle(l) ? ` - ${levelTitle(l)}` : ''}</option>)}
                </select>
              </label>
            )}
            {rules}
            <label>Command the Beasts
              <input type="checkbox" checked={settings.commandTheBeasts ?? false} disabled={busy}
                onChange={e => change({ commandTheBeasts: e.currentTarget.checked })} />
            </label>
            <label>Seed
              <input type="number" value={settings.seed ?? ''} placeholder="random if empty" disabled={busy}
                onChange={e => { const v = e.currentTarget.value.trim(); change({ seed: v === '' || !Number.isInteger(Number(v)) ? null : Number(v) }); }} />
            </label>
          </>
        )}
        <div class="players-head">
          <h2>Players</h2>
          {isCreator && !lobby.started && (
            <select aria-label="# of Players" title="Number of players" value={settings.seats} disabled={busy} onChange={e => change({ seats: Number(e.currentTarget.value) })}>
              {[2, 3, 4].map(n => {
                const tooFew = n < lobby.seats.filter(s => s.claimed).length; // there are more players than that: one has to go first
                return <option key={n} value={n} disabled={tooFew}>{n}{tooFew ? ' (too few for the players here)' : ''}</option>;
              })}
            </select>
          )}
        </div>
        {/* A square for each seat. Where there is something to do with a seat, the whole square is the button for it. */}
        <ol class="seats">
          {lobby.seats.map((s, i) => {
            const action = i === mine && held
              ? { kind: 'seat-link', label: seatLinkCopied ? 'Link copied' : 'Play on another device', icon: seatLinkCopied ? <CheckIcon /> : <DeviceIcon />, run: () => void copySeatLink(),
                  help: 'Play on another device: copies a link that opens your seat on a phone or another computer. Keep it private: anyone who has it can play your seat.' }
              : !s.claimed && mine !== null && !lobby.started
              ? { kind: 'seat-link', label: 'Invite a player', icon: null, run: () => void copyInvite(i), help: "Copies this table's link. Whoever opens it can take a free seat." }
              : s.claimed && isCreator && i !== 0 && !lobby.started && held
              ? { kind: 'seat-remove', label: `Remove ${s.name}`, icon: <CrossIcon />, help: `Remove ${s.name} from the table`,
                  run: () => { if (window.confirm(`Remove ${s.name} from the table?`)) void act(() => removeLobbyPlayer(tableId, held.token, i)); } }
              : null;
            const content = (
              <>
                {s.claimed && (s.spirit && s.spirit !== RANDOM
                  ? <img class="seat-spirit" src={badgeUrl(s.spirit)} alt={s.spirit} title={s.spirit} draggable={false} />
                  : <span class="seat-spirit none" role="img" aria-label={s.spirit ? 'Random spirit' : 'no spirit yet'}>{s.spirit ? '?' : ''}</span>)}
                <span class="seat-name">
                  {s.claimed ? <b>{s.name}</b> : <span class="muted">(free)</span>}
                  {i === mine && <span class="seat-mine" role="img" aria-label="your seat">*</span>}
                </span>
                {!s.claimed && action && <span class="seat-invite">{inviteCopied === i ? 'Link copied' : 'Invite a player'}</span>}
                {action?.icon && <span class="seat-icon">{action.icon}</span>}
                {/* a random board is not worth saying: only a chosen one is shown */}
                <span class="seat-board">{s.board && s.board !== RANDOM ? `Board ${s.board}` : ''}</span>
              </>
            );
            return (
              <li key={i}>
                {action
                  ? <button type="button" class={`seat ${action.kind}`} disabled={busy} aria-label={action.label} title={action.help} onClick={action.run}>{content}</button>
                  : <div class="seat">{content}</div>}
              </li>
            );
          })}
        </ol>
        {isCreator && !lobby.started && (
          <>
            {/* not yet a button until the game can start: a greyed-out one reads as neither a button nor a message */}
            <div class="start">
              {lobby.ready
                ? <button type="button" disabled={busy} onClick={() => held && void act(() => startLobby(tableId, held.token))}>Start the game</button>
                : <p class="muted" role="status">Waiting on Players</p>}
            </div>
          </>
        )}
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

      {mine !== null && !lobby.started && held && (
        <section class="panel">
          <h2>Your spirit and board</h2>
          <div class="field">
            <span class="field-label">Spirit</span>
            <SpiritPicker spirits={options?.spirits ?? []} recent={recentSpirits()} value={myChoice ?? ''} taken={taken} random={RANDOM} disabled={busy}
              onChange={s => void act(() => chooseLobbySpirit(tableId, held.token, s || null))} />
          </div>
          {myChoice && options?.aspects[myChoice] && (
            <div class="aspects" role="group" aria-label="Aspects">
              {options.aspects[myChoice]!.map(a => {
                const chosen = lobby.seats[mine]?.aspects ?? [];
                const clash = chosen.find(c => options.aspectConflicts[myChoice]?.[a]?.includes(c)); // both replace the same thing
                return (
                  <label key={a} title={clash ? `Cannot be taken with ${clash}` : undefined}>
                    <input type="checkbox" checked={chosen.includes(a)} disabled={busy || !!clash}
                      onChange={e => void act(() => chooseLobbySpirit(tableId, held.token, myChoice, e.currentTarget.checked ? [...chosen, a] : chosen.filter(c => c !== a)))} />
                    {a}
                  </label>
                );
              })}
            </div>
          )}
          <label>Board
            <select value={myBoardChoice ?? RANDOM} disabled={busy} onChange={e => void chooseBoard(e.currentTarget.value)}>
              <option value={RANDOM}>Random</option>
              {(options?.boards ?? []).map(board => <option key={board} value={board} disabled={takenBoards.has(board)}>{board}{takenBoards.has(board) ? ' (taken)' : ''}</option>)}
            </select>
          </label>
          {boardTaken && (
            <div class="board-taken" role="alert">
              <p class="error">{boardTaken.message}</p>
              <ul class="options">
                {boardTaken.free.map(board => <li key={board}><button type="button" disabled={busy} onClick={() => void chooseBoard(board)}>Board {board}</button></li>)}
              </ul>
            </div>
          )}
          {!isCreator && <button type="button" disabled={busy}
            onClick={() => { leaving.current = true; void act(() => leaveLobby(tableId, held.token), () => { forgetSeat(tableId, held.token); leaveTableScreen(); }).finally(() => { leaving.current = false; }); }}>Leave the table</button>}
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

const iconProps = { viewBox: '0 0 24 24', width: 15, height: 15, 'aria-hidden': true, fill: 'none', stroke: 'currentColor', 'stroke-width': 2.2, 'stroke-linecap': 'round', 'stroke-linejoin': 'round' } as const;
/** A phone: "play on another device". */
const DeviceIcon = () => <svg {...iconProps}><rect x="6" y="2" width="12" height="20" rx="2.5" /><path d="M11 18h2" /></svg>;
const CheckIcon = () => <svg {...iconProps}><path d="M4 12.5l5 5L20 6.5" /></svg>;
const CrossIcon = () => <svg {...iconProps}><path d="M6 6l12 12M18 6L6 18" /></svg>;
