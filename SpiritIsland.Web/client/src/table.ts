import { useEffect, useRef, useState } from 'preact/hooks';
import { answerTable, getTable, getTableStatic, handOverSeat, stepTable, submitTable } from './api/client';
import { watchChanges } from './api/events';
import type { DecisionView, GameView, OracleResponse, StaticView, StepDecisionView, StepRequest, SubmitView, TableView } from './api/model';
import type { GameActions, GameState } from './game';
import { claimLink, forgetSeat, seatLink } from './tables';

/**
 * Client state for a seat at a started table (docs/web-multi-player/plan.md, steps 6 to 8). It gives the game screen the same shape the solo game
 * does (a state and a set of actions), so the same screen is used. The difference is how an action is made: the player picks an action from the
 * menu of the step, then answers the decisions of that action one at a time; the server says what each pick needs next (`step`), and when the
 * picks are the whole action it is submitted. Other spirits' decisions are not asked here: the action waits for them on their side channel.
 */

/** What the table screen shows besides the game: who the step waits for, and the questions other spirits' actions left for this seat. */
export interface TableExtra {
  table: TableView | null;
  /** True when this seat has nothing to do until others are done. */
  waiting: boolean;
  /** Answers a question on the side channel. */
  answer(questionId: number, option: string): Promise<void>;
  /** An action of this seat that is waiting for another spirit's answer, in words. */
  waitingNote: string | null;
  /** A link that gives this seat to whoever opens it, to play it on another device. */
  seatLink: string;
  /** When (this browser's clock) the table last arrived from the server, for counting down to when this seat may answer for another spirit. */
  receivedAt: number;
  /** Hands a seat over (this seat when its player is leaving, or another seat whose player has been away long enough). */
  handOver(seat: number): Promise<void>;
  /** The claim link of a seat that has just been handed over, to give to the player who takes it. */
  handedOver: { seat: number; link: string; leaving: boolean } | null;
  /** The player has the link: closes it (and leaves the table when it was their own seat). */
  closeHandedOver(): void;
}

/** The steps whose only action starts by itself (see `apply`). */
// (the Invader phase is run by the server; it offers seat 0 an Invader action only when that action needs seat 0's decision)
const STARTS_BY_ITSELF = new Set(['PlayCards', 'EndGrowth', 'TimePasses', 'Invaders']);

const MENU_PROMPTS: Record<string, string> = {
  Init: 'Choose a starting action',
  Growth: 'Growth: choose an action',
  PlayCards: 'Play your cards',
  EndGrowth: 'Finish Growth (it asks you something)',
  Fast: 'Fast: choose a power, or Done',
  Slow: 'Slow: choose a power, or Done',
  Invaders: 'Invader phase: resolve the next action',
  TimePasses: 'Time passes: answer your prompt',
};

/** The choice of what to do next, as a decision the decision panel can show. */
function menuDecision(table: TableView): DecisionView | null {
  if (table.result || table.menu.actions.length === 0) return null;
  // Powers and growth actions come with what they could target (a power with each land it could hit, a growth action with the spirit), so a power can be
  // dragged onto a land and a growth action onto the spirit, as in a solo game.
  if (table.menu.decision) return { ...table.menu.decision, prompt: MENU_PROMPTS[table.menu.kind] ?? table.menu.kind };
  return {
    prompt: MENU_PROMPTS[table.menu.kind] ?? table.menu.kind,
    options: table.menu.actions.map(a => ({ id: a, label: a, target: { kind: 'action' } })),
  };
}

interface Local {
  table: TableView | null;
  staticView: StaticView | null;
  /** The action being built (an option of the menu), and the picks made in it so far. Null when the player is at the menu. */
  action: string | null;
  /** The target chosen together with the action (a land or a spirit), when it was chosen as a power dropped on its target. */
  target: string | null;
  picks: string[];
  /** The action and picks that drew power cards the player has seen, as the server keeps them: they can't be undone. */
  locked: StepRequest | null;
  /** The decision of the action being built, once the server has said what it needs next. */
  next: DecisionView | null;
  /** The game as the picks so far leave it (a card played is in play): shown while the action is built, though nothing is applied until it is submitted. */
  preview: GameView | null;
  busy: boolean;
  notice: string | null;
  error: string | null;
  waitingNote: string | null;
  receivedAt: number;
  handedOver: { seat: number; link: string; leaving: boolean } | null;
  /** This player is giving their own seat away: set before the call, because the server's change event can arrive before its answer. */
  leaving: boolean;
}

const empty: Local = { table: null, staticView: null, action: null, target: null, picks: [], locked: null, next: null, preview: null, busy: false, notice: null, error: null, waitingNote: null, receivedAt: 0, handedOver: null, leaving: false };

export function useTable( tableId: string, token: string, onLeave: () => void ): [GameState, GameActions, TableExtra] {
  const [local, setLocal] = useState<Local>(empty);
  const latest = useRef(local);
  const autoStarted = useRef(''); // the table version and step whose single action was last started by itself
  latest.current = local;
  const update = (patch: Partial<Local>) => {
    latest.current = { ...latest.current, ...patch };
    setLocal(latest.current);
  };

  /** Takes a table from the server as the newest truth. */
  const apply = async (table: TableView, patch: Partial<Local> = {}) => {
    update({ ...patch, table, busy: false, receivedAt: Date.now() });
    // A step with one thing to do and no choice about doing it (playing the cards once Growth is done, ending Growth when that asks something, a
    // time-passes prompt) starts by itself, as in a solo game: the player sees its first decision, not a button to start it. Once per table version,
    // so going back from its first decision (Undo) leaves the button there.
    const menu = table.menu;
    const start = `${table.version}:${menu.kind}`;
    if (STARTS_BY_ITSELF.has(menu.kind) && menu.actions.length === 1 && latest.current.action === null && !latest.current.leaving && autoStarted.current !== start) {
      autoStarted.current = start;
      void advance(menu.actions[0]!, []);
    }
    if (latest.current.staticView?.staticVersion !== table.staticVersion) {
      const loaded = await getTableStatic(tableId, token);
      if (loaded.ok) update({ staticView: loaded.value });
      else update({ error: loaded.message });
    }
  };

  const refresh = async () => {
    if (latest.current.leaving) return; // the player gave their seat away: its token no longer works, so there is nothing to ask for
    const loaded = await getTable(tableId, token);
    if (!loaded.ok) {
      if (loaded.message.includes('does not belong')) { // the seat was handed over (the table gave it to somebody else while this player was away)
        forgetSeat(tableId, token);
        window.alert('Your seat was handed over to another player, so you are back at the start.');
        onLeave();
        return;
      }
      update({ error: loaded.message });
      return;
    }
    const before = latest.current.table;
    await apply(loaded.value);
    // Other seats acted while an action was being built: its next decision may be different now, so ask again (a pick that no longer fits is dropped).
    const s = latest.current;
    if (before && before.version !== loaded.value.version && s.action !== null && !s.busy) await advance(s.action, s.picks, true, s.target);
  };

  /** Asks what the picks so far need next. When the picks are the whole action, or the next decision is another spirit's, the action is submitted. */
  const advance = async (action: string, picks: string[], quiet = false, target: string | null = latest.current.target): Promise<void> => {
    update({ busy: true, error: null, action, picks, target });
    const result = await stepTable(tableId, token, action, picks, target);
    if (!result.ok) { update({ busy: false, error: result.message }); return; }
    const step = result.value;
    const locked = step.locked ?? null;
    if (step.note && locked) { // these picks left out ones that drew cards: the server answered for those instead
      ({ action, picks } = locked);
      target = locked.target ?? null;
      update({ action, picks, target, notice: step.note });
    }
    update({ locked });
    if (step.outcome === 'Invalid') {
      const bad = step.badPick;
      if (bad === null || bad === undefined) { // the action itself is not there any more
        update({ busy: false, action: null, target: null, picks: [], next: null, preview: null, notice: step.why ?? 'That action is not possible any more.' });
        return;
      }
      // A pick does not fit: keep the picks before it and ask again from there.
      update(quiet ? { notice: `Another spirit changed the game, so part of your action was undone: ${step.why ?? 'a pick no longer fits'}` } : { error: step.why ?? 'That does not fit.' });
      await advance(action, picks.slice(0, bad), quiet, target);
      return;
    }
    if (step.outcome === 'NeedsPick' && step.next && step.next.yours) {
      update({ busy: false, next: step.next.decision, preview: step.preview ?? null });
      return;
    }
    await submit(action, picks, target); // complete, or it goes on to another spirit's decision
  };

  const submit = async (action: string, picks: string[], target: string | null = null): Promise<void> => {
    update({ busy: true, error: null });
    const version = latest.current.table?.version ?? 0;
    const result = await submitTable(tableId, token, version, action, picks, target);
    if (!result.ok) { update({ busy: false, error: result.message }); return; }
    const done = result.value;
    const clear = { action: null, target: null, picks: [], next: null, preview: null };
    switch (done.outcome) {
      case 'Accepted':
        await apply(done.table, { ...clear, locked: null, waitingNote: null });
        return;
      case 'WaitingForAnotherSpirit':
        await apply(done.table, { ...clear, locked: null, waitingNote: waitingText(done, done.table) });
        return;
      case 'Incomplete':
        await apply(done.table, { next: done.next?.decision ?? null });
        return;
      default: // Rejected: nothing was applied; say what the others did meanwhile
        await apply(done.table, { ...clear, notice: rejectedText(done) });
    }
  };

  const actions: GameActions = {
    async start() { /* a table's game is started from its lobby */ },
    async open() { await refresh(); },
    async choose(optionId) {
      const s = latest.current;
      if (s.busy) return;
      if (s.action === null) {
        // an option of the menu: an action, or an action together with its target (a power dropped on a land, a growth dropped on the spirit)
        const act = s.table?.menu.acts?.find(a => a.id === optionId);
        const action = act?.action ?? optionId;
        if (action === 'Done') await submit(action, []);
        else await advance(action, [], false, act?.target ?? null);
      } else {
        await advance(s.action, [...s.picks, optionId]);
      }
    },
    async undo() {
      const s = latest.current;
      if (s.busy || s.action === null) return;
      if (lockedCount(s) > 0 && s.picks.length + 1 <= lockedCount(s)) return; // (picks that drew cards can't be undone: the server keeps them anyway)
      if (s.picks.length === 0) update({ action: null, target: null, next: null, preview: null });
      else await advance(s.action, s.picks.slice(0, -1));
    },
    leave: onLeave,
    dismissMessages() { update({ notice: null, error: null }); },
  };

  // Load once, then whenever the server says the table changed.
  useEffect(() => {
    void refresh();
    return watchChanges(`/api/tables/${encodeURIComponent(tableId)}/events`, { 'X-Seat-Token': token }, () => void refresh());
  }, [tableId, token]);

  const table = local.table;
  const decision = local.action !== null ? local.next : table ? menuDecision(table) : null;
  const response: OracleResponse | null = table ? {
    gameId: table.gameId,
    checkpointVersion: table.version,
    picks: local.action !== null ? [local.target ? `${local.action} => ${local.target}` : local.action, ...local.picks] : [],
    lockedPicks: lockedCount(local),
    canRewind: false, // (a table has no rewind)
    staticVersion: table.staticVersion,
    view: local.action !== null && local.preview ? local.preview : table.game, // (while an action is built: the game as its picks leave it)
    decision,
    result: table.result,
    // a line that a spirit's own action caused says whose it is (the Invader phase's and the phase markers are nobody's)
    log: table.log.map(l => ({ kind: l.kind, move: l.move, invader: l.invader, notice: l.notice, text: (l.kind === 'other' || l.kind === 'choice') && l.step !== 'Invaders' && table.seats[l.seat] ? `${table.seats[l.seat]?.name}: ${l.text}` : l.text })),
  } : null;

  const state: GameState = {
    gameId: table?.gameId ?? null, checkpointVersion: table?.version ?? 0, picks: response?.picks ?? [], lockedPicks: lockedCount(local), response,
    staticView: local.staticView, busy: local.busy, notice: local.notice, error: local.error,
  };
  const extra: TableExtra = {
    table,
    waiting: table !== null && decision === null && table.result === null,
    waitingNote: local.waitingNote,
    seatLink: seatLink(tableId, token),
    receivedAt: local.receivedAt,
    handedOver: local.handedOver,
    async handOver(seat) {
      const own = seat === latest.current.table?.yourSeat;
      update({ busy: true, error: null, leaving: own });
      const result = await handOverSeat(tableId, token, seat);
      if (!result.ok) { update({ busy: false, error: result.message, leaving: false }); return; }
      update({ busy: false, handedOver: { seat, link: claimLink(tableId, result.value.claimCode), leaving: seat === latest.current.table?.yourSeat } });
      if (seat !== latest.current.table?.yourSeat) await refresh(); // (somebody else's seat: the table now shows it vacant)
    },
    closeHandedOver() {
      const handed = latest.current.handedOver;
      update({ handedOver: null });
      if (handed?.leaving) { forgetSeat(tableId, token); onLeave(); } // the player's token is dead: back to the start
    },
    async answer(questionId, option) {
      update({ busy: true, error: null });
      const answered = await answerTable(tableId, token, questionId, option);
      if (answered.ok) await apply(answered.value);
      else update({ busy: false, error: answered.message });
    },
  };
  return [state, actions, extra];
}

/**
 * How many of the picks shown (the action, then its picks) drew power cards and can't be undone: the action and the locked picks, while the
 * action being built is the locked one.
 */
function lockedCount(s: Local): number {
  const locked = s.locked;
  return locked && s.action === locked.action && (s.target ?? null) === (locked.target ?? null) ? 1 + locked.picks.length : 0;
}

function waitingText(done: SubmitView, table: TableView): string {
  const next: StepDecisionView | null | undefined = done.next;
  const who = next ? table.seats[next.seat] : undefined;
  return who ? `Waiting for ${who.name} (${who.spirit}) to answer: ${next?.decision.prompt}` : 'Waiting for another spirit to answer.';
}

function rejectedText(done: SubmitView): string {
  const since = done.since.flatMap(c => c.log);
  return `${done.why ?? 'That action no longer fits.'}${since.length > 0 ? ` Meanwhile: ${since.join('; ')}` : ''} Choose again.`;
}
