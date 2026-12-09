import { spiritImageUrl } from './spiritImage';
import { AdversaryRules, flagUrl } from './adversary';
import { SpiritPicker } from './SpiritPicker';
import { useEffect, useState } from 'preact/hooks';
import { createLobby, getSetupOptions, listGames } from './api/client';
import type { GameSummary, NewGameRequest, SetupOptions } from './api/model';
import { useFavicon } from './favicon';
import { gamesPlayedHere, noteSpirit, recentSpirits } from './recent';
import { holdSeat, openTable, tablesHeld } from './tables';

interface Props {
  busy: boolean;
  error: string | null;
  onStart(request: NewGameRequest): void;
  onOpen(gameId: string): void;
}

type Tab = 'solo' | 'multi';
const TAB_KEY = 'si:lobby-tab';

/** The tab last used here; Solo the first time. */
function savedTab(): Tab {
  try { return localStorage.getItem(TAB_KEY) === 'multi' ? 'multi' : 'solo'; } catch { return 'solo'; }
}

/** The start screen, in two tabs. Solo: a new game, or a saved one. Multi-player: make a table, or go back to one of yours. */
export function Lobby({ busy, error, onStart, onOpen }: Props) {
  const [options, setOptions] = useState<SetupOptions | null>(null);
  const [games, setGames] = useState<GameSummary[]>([]);
  const [loadError, setLoadError] = useState<string | null>(null);

  const [recent, setRecent] = useState<string[]>(recentSpirits);
  const [spirit, setSpirit] = useState('');
  const [aspects, setAspects] = useState<string[]>([]);
  const [board, setBoard] = useState('');
  const [adversary, setAdversary] = useState('');
  const [level, setLevel] = useState(0);
  const [seed, setSeed] = useState('');
  const [beasts, setBeasts] = useState(true); // Command the Beasts
  const [hostName, setHostName] = useState('');
  const [hostError, setHostError] = useState<string | null>(null);
  const tables = tablesHeld();
  const [tab, setTab] = useState<Tab>(savedTab);
  const showTab = (next: Tab) => {
    setTab(next);
    try { localStorage.setItem(TAB_KEY, next); } catch { /* it just is not remembered */ }
  };
  const named = hostName.trim() !== ''; // a table is not made without a name for its creator

  const host = async (e: Event) => {
    e.preventDefault();
    if (!named) { setHostError('Enter your name to make a table.'); return; }
    const r = await createLobby(hostName.trim(), { seats: 2, adversaryLevel: 0, commandTheBeasts: true });
    if (!r.ok) { setHostError(r.message); return; }
    holdSeat(r.value.lobby.id, { token: r.value.token, seat: 0, name: hostName.trim() });
    openTable(r.value.lobby.id);
  };

  useEffect(() => {
    getSetupOptions().then(r => {
      if (!r.ok) { setLoadError(r.message); return; }
      setOptions(r.value);
    });
    listGames().then(r => {
      if (!r.ok) return;
      const mine = gamesPlayedHere(r.value);
      setGames(mine);
      // Before any spirit has been noted, the spirits of the games played here are the recent ones.
      setRecent(now => now.length > 0 ? now : [...new Set(mine.map(g => g.spirit))].slice(0, 4));
    });
  }, []);

  useFavicon(spirit || null); // the tab shows the spirit being picked
  const levels = options?.adversaries[adversary] ?? [];
  const adversaryInfo = adversary ? options?.adversaryInfo[adversary] : undefined;
  const levelTitle = (l: number) => adversaryInfo?.levels.find(x => x.level === l)?.title;
  const chooseSpirit = (next: string) => { if (next !== spirit) setAspects([]); setSpirit(next); };
  const spiritAspects = spirit ? options?.aspects[spirit] : undefined;

  const submit = (e: Event) => {
    e.preventDefault();
    const parsed = seed.trim() === '' ? undefined : Number(seed);
    // No board chosen means any board: pick one now, so the game says which it is.
    noteSpirit(spirit);
    const boards = options?.boards ?? [];
    const chosenBoard = board || boards[Math.floor(Math.random() * boards.length)] || '';
    onStart({
      spirit, board: chosenBoard,
      seed: parsed !== undefined && Number.isInteger(parsed) ? parsed : undefined,
      adversary: adversary || undefined,
      adversaryLevel: adversary ? level : 0,
      commandTheBeasts: beasts,
      aspects: aspects.length > 0 ? aspects : undefined,
    });
  };

  return (
    <main class="lobby">
      <h1>Spirit Island</h1>
      {(error ?? loadError) && <p class="error" role="alert">{error ?? loadError}</p>}

      <div class="tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'solo'} onClick={() => showTab('solo')}>Solo</button>
        <button type="button" role="tab" aria-selected={tab === 'multi'} onClick={() => showTab('multi')}>Multi-player</button>
      </div>

      {tab === 'solo' && <form class="panel" onSubmit={submit}>
        <h2>New game</h2>
        <div class="field">
          <span class="field-label">Spirit</span>
          {/* The spirits played last come first, in a row of their own, so the one played all the time is easy to find. */}
          <SpiritPicker spirits={options?.spirits ?? []} recent={recent} value={spirit} onChange={chooseSpirit} />
        </div>
        {spirit && <img key={spirit} class="spirit-preview" src={spiritImageUrl(spirit)} alt={spirit} onError={e => { e.currentTarget.style.display = 'none'; }} />}
        {spiritAspects && (
          <div class="aspects" role="group" aria-label="Aspects">
            <span class="field-label">Aspects <span class="muted">(optional)</span></span>
            {spiritAspects.map(a => {
              const clash = aspects.find(c => options?.aspectConflicts[spirit]?.[a]?.includes(c)); // both replace the same thing
              return (
                <label key={a} title={clash ? `Cannot be taken with ${clash}` : undefined}>
                  <input type="checkbox" checked={aspects.includes(a)} disabled={!!clash}
                    onChange={e => setAspects(e.currentTarget.checked ? [...aspects, a] : aspects.filter(c => c !== a))} />
                  {a}
                </label>
              );
            })}
          </div>
        )}
        <label>Board
          <select value={board} onChange={e => setBoard(e.currentTarget.value)}>
            <option value="">(random)</option>
            {options?.boards.map(b => <option key={b} value={b}>{b}</option>)}
          </select>
        </label>
        <label>Adversary
          <select value={adversary} onChange={e => { setAdversary(e.currentTarget.value); setLevel(0); }}>
            <option value="">(none)</option>
            {Object.keys(options?.adversaries ?? {}).map(a => <option key={a} value={a}>{a}</option>)}
          </select>
        </label>
        {adversary && (
          <>
            <label>Level
              <select value={level} onChange={e => setLevel(Number(e.currentTarget.value))}>
                {levels.map(l => <option key={l} value={l}>{l}{levelTitle(l) ? ` - ${levelTitle(l)}` : ''}</option>)}
              </select>
            </label>
            {adversaryInfo && (
              <div class="setup-rules" aria-label={`${adversary}'s rules at level ${level}`}>
                <img class="setup-flag" src={flagUrl(adversary)} alt="" />
                <AdversaryRules lossCondition={adversaryInfo.lossCondition} levels={adversaryInfo.levels} upTo={level} />
              </div>
            )}
          </>
        )}
        <label>Seed (blank for a random game)
          <input type="number" value={seed} onInput={e => setSeed(e.currentTarget.value)} />
        </label>
        <label class="check">Command the Beasts
          <input type="checkbox" checked={beasts} onChange={e => setBeasts(e.currentTarget.checked)} />
        </label>
        <button type="submit" disabled={busy || !options || !spirit} title={spirit ? undefined : 'Choose a spirit first'}>{busy ? 'Starting...' : 'Start'}</button>
      </form>}

      {tab === 'multi' && <form class="panel" onSubmit={e => void host(e)}>
        <h2>Play with others</h2>
        <p class="muted">Make a table, then send the link to the other players.</p>
        {hostError && <p class="error" role="alert">{hostError}</p>}
        <label>Your name
          <input type="text" value={hostName} maxLength={30} required onInput={e => setHostName(e.currentTarget.value)} />
        </label>
        <button type="submit" disabled={!named}>Make a table</button>
        {!named && <span class="muted">Enter your name to make a table.</span>}
      </form>}

      {tab === 'multi' && tables.length > 0 && (
        <section class="panel">
          <h2>Your tables</h2>
          <ul class="saved">
            {tables.map(t => (
              <li key={t.id}>
                <button type="button" onClick={() => openTable(t.id, t.held.token)}>
                  Table {t.id} - seat {t.held.seat + 1} as {t.held.name}
                  <span class="muted"> - {new Date(t.held.when).toLocaleString()}</span>
                </button>
              </li>
            ))}
          </ul>
        </section>
      )}

      {tab === 'solo' && games.length > 0 && (
        <section class="panel">
          <h2>Saved games <span class="muted">(played here in the last month)</span></h2>
          <ul class="saved">
            {games.map(g => (
              <li key={g.gameId}>
                <button type="button" disabled={busy} onClick={() => onOpen(g.gameId)}>
                  {g.spirit} - board {g.board} - seed {g.seed}{g.adversary ? ` - ${g.adversary}` : ''}{g.over ? ' - finished' : ''}
                  <span class="muted"> - {new Date(g.lastPlayed).toLocaleString()}</span>
                </button>
              </li>
            ))}
          </ul>
        </section>
      )}
    </main>
  );
}
