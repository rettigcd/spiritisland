import type { ComponentChildren } from 'preact';
import { useEffect, useState } from 'preact/hooks';
import type { TableExtra } from './table';

const PHASES: { step: string; name: string; icon?: string }[] = [
  { step: 'Growth', name: 'Growth', icon: 'icon_phase_growth' },
  { step: 'Fast', name: 'Fast', icon: 'icon_fast' },
  { step: 'Invaders', name: 'Invader' },
  { step: 'Slow', name: 'Slow', icon: 'icon_slow' },
  { step: 'TimePasses', name: 'Time Passes' },
];

/** The top line of the game screen: the round's number, its phases, then the menu. */
function PhaseRow({ round, menu, children }: { round: number; menu: ComponentChildren; children?: ComponentChildren }) {
  return <div class="phase-row"><span class="phase-round">Round {round}</span>{children}{menu}</div>;
}

/**
 * The round's phases for a solo game (the same bar as at a table, with a single line, the player's, in the current phase) at the top of the screen,
 * with the menu at its end, then the status bar under it.
 */
export function SoloPhaseBar({ phase, round, menu, status }: { phase: string; round: number; menu: ComponentChildren; status: ComponentChildren }) {
  const step = phase === 'Init' ? 'Growth' : phase === 'FastOrSlow' ? 'Fast' : phase;
  return (
    <>
      <PhaseRow round={round} menu={menu}><ol class="phase-bar" data-step={step} aria-label="The round's phases">
        {PHASES.map(p => {
          const current = step === p.step;
          return (
            <li key={p.step} class={current ? 'phase current' : 'phase'} aria-current={current ? 'step' : undefined} aria-label={p.name} title={p.name}
              style={p.icon ? { '--phase-picture': `url(/img/icons/${p.icon}.png)` } : undefined}>
              <span class="phase-lines">{current && <span class="phase-line you" role="img" aria-label="You" />}</span>
            </li>
          );
        })}
      </ol></PhaseRow>
      {status}
    </>
  );
}

/**
 * What a table adds to the game screen: the round's phases at the top (with the menu at their end, and the status bar under them), with who is still busy in the current one, a note when this seat's action is waiting for another
 * spirit, and the side channel: the questions other spirits' actions left for this seat (or, once a spirit has taken too long, for the spirit it
 * would have asked).
 */
export function TableBar({ extra, busy, onLeave, round, menu, status }: { extra: TableExtra; busy: boolean; onLeave(): void; round: number; menu: ComponentChildren; status: ComponentChildren }) {
  const table = extra.table;
  const [overDismissed, setOverDismissed] = useState(false); // the player chose to look at the island after the game ended
  // one tick a second while this seat's action waits for another spirit: the time until it may answer for that spirit counts down
  const [now, setNow] = useState(Date.now());
  const away = table?.seats.some(s => !s.vacant && !s.present && 0 < s.awaySeconds) ?? false;
  const counting = (table?.waiting != null && 0 < table.waiting.answerableInSeconds) || away;
  const [waitedFor, setWaitedFor] = useState<number | null>(null); // the seat whose absence the player chose to keep waiting for (until it comes back and goes again)
  useEffect(() => {
    if (!counting) return;
    const timer = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, [counting]);
  if (!table) return <><PhaseRow round={round} menu={menu} />{status}</>;
  const wait = table.waiting;
  const secondsLeft = wait ? Math.max(0, wait.answerableInSeconds - Math.floor((now - extra.receivedAt) / 1000)) : 0;
  const elapsed = Math.floor((now - extra.receivedAt) / 1000);
  const awayFor = (i: number) => { const s = table.seats[i]; return s && !s.vacant && !s.present ? s.awaySeconds + elapsed : 0; };
  const minutes = (seconds: number) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
  // The seats the table is waiting for that have gone, or been given up: the table can wait or hand the seat to somebody else.
  const stalled = table.result ? [] : table.seats
    .map((s, i) => ({ s, i }))
    .filter(({ s, i }) => i !== table.yourSeat && (s.vacant || table.absentAfterSeconds <= awayFor(i)) && (!s.done || s.vacant));
  return (
    <>
    {/* Everybody is in the same phase: its section has a line for each player, in the middle while they are busy and to the right once done. */}
    <PhaseRow round={round} menu={menu}><ol class="phase-bar" data-step={table.step} aria-label="The round's phases">
      {PHASES.map(phase => {
        const current = !table.result && (table.step === phase.step || (table.step === 'Init' && phase.step === 'Growth'));
        return (
          <li key={phase.step} class={current ? 'phase current' : 'phase'} aria-current={current ? 'step' : undefined} aria-label={phase.name} title={phase.name}
            style={phase.icon ? { '--phase-picture': `url(/img/icons/${phase.icon}.png)` } : undefined}>
            <span class="phase-lines">
              {current && table.seats.map((s, i) => {
                const away = !s.vacant && !s.present && i !== table.yourSeat && 30 <= awayFor(i); // (not for a mere page refresh)
                const done = s.done && table.step !== 'Invaders'; // nobody takes a turn in the Invader phase: it is running
                const note = s.vacant ? ': waiting for a new player' : away ? `: away ${minutes(awayFor(i))}` : done ? ': done' : '';
                const label = `${s.name} (${s.spirit})${note}`;
                return <span key={i} role="img" aria-label={label} title={label}
                  class={['phase-line', i === table.yourSeat ? 'you' : '', done ? 'done' : '', s.vacant || away ? 'away' : ''].join(' ')} />;
              })}
            </span>
          </li>
        );
      })}
    </ol></PhaseRow>
    {status}
    <div class="table-bar">
      {table.result && !overDismissed && (
        <section class={`panel game-over ${table.result.outcome.toLowerCase()}`} role="alert" aria-label="The game is over">
          <h2>{table.result.outcome === 'Victory' ? 'Victory!' : table.result.outcome === 'Defeat' ? 'Defeat' : 'The game is over'}</h2>
          <p>{table.result.cause}</p>
          <p class="muted">Round {table.game.round}. Players: {table.seats.map(s => `${s.name} (${s.spirit})`).join(', ')}.</p>
          <p>
            <button type="button" onClick={() => setOverDismissed(true)}>Look at the island</button>{' '}
            <button type="button" onClick={onLeave}>Back to the start</button>
          </p>
        </section>
      )}
      {extra.handedOver && (
        <section class="panel claim-link" role="status">
          <h2>{extra.handedOver.leaving ? 'Your seat is free' : `${table.seats[extra.handedOver.seat]?.spirit ?? 'The seat'} is free`}</h2>
          <p class="muted">Give this link to the player who takes the seat. It works once, and the game carries on exactly as it was.</p>
          <p><input type="text" readOnly value={extra.handedOver.link} onFocus={e => e.currentTarget.select()} style="width:100%" /></p>
          <p>
            <button type="button" onClick={() => void navigator.clipboard.writeText(extra.handedOver!.link).catch(() => window.prompt('Copy this link:', extra.handedOver!.link))}>Copy link</button>{' '}
            <button type="button" onClick={extra.closeHandedOver}>{extra.handedOver.leaving ? 'Done (leave the table)' : 'Done'}</button>
          </p>
        </section>
      )}
      {stalled.filter(({ i }) => waitedFor !== i).map(({ s, i }) => (
        <section key={i} class="panel absent" role="status">
          {s.vacant
            ? <p><strong>{table.seats[i]?.spirit}</strong>'s seat is waiting for a new player, and the table waits for it.</p>
            : <p><strong>{s.name}</strong> ({s.spirit}) has been away for {minutes(awayFor(i))}.</p>}
          <p>
            <button type="button" disabled={busy} onClick={() => setWaitedFor(i)}>Wait</button>{' '}
            <button type="button" disabled={busy} onClick={() => void extra.handOver(i)}>{s.vacant ? 'Get a new link for the seat' : 'Hand the seat over'}</button>
          </p>
        </section>
      ))}
      {table.step === 'Invaders' && table.invaderNext && <p class="muted">Invader phase: next is <strong>{table.invaderNext}</strong>.</p>}
      {wait && (
        <p class="notice" role="status">
          Waiting for {table.seats[wait.seat]?.name} ({table.seats[wait.seat]?.spirit}) to answer for your {wait.action}: {wait.prompt}{' '}
          {secondsLeft > 0 ? <span class="muted">You can answer for them in {Math.floor(secondsLeft / 60)}:{String(secondsLeft % 60).padStart(2, '0')}.</span> : <span class="muted">You can answer for them now (see below).</span>}
        </p>
      )}
      {!wait && extra.waitingNote && <p class="notice" role="status">{extra.waitingNote}</p>}
      {table.questions.length > 0 && (
        <section class="panel questions" aria-label="Questions for you">
          <h2>Questions for you <span class="badge">{table.questions.length}</span></h2>
          {table.questions.map(q => {
            const asker = table.seats[q.askedBy];
            const forWhom = q.seat === table.yourSeat ? null : table.seats[q.seat];
            return (
              <div key={q.id} class="question">
                <p>
                  <strong>{asker?.name ?? 'Another spirit'}</strong>'s {q.action} needs {forWhom ? <>an answer for <strong>{forWhom.name}</strong> (who has taken too long)</> : 'your answer'}: {q.prompt}
                </p>
                <ul class="options">
                  {q.options.map(option => (
                    <li key={option}><button type="button" disabled={busy} onClick={() => void extra.answer(q.id, option)}>{option}</button></li>
                  ))}
                </ul>
              </div>
            );
          })}
        </section>
      )}
    </div>
    </>
  );
}
