import { useEffect, useRef, useState } from 'preact/hooks';
import { answerTable, getTable, getTableStatic, stepTable, submitTable } from './api/client';
import { watchChanges } from './api/events';
import type { DecisionView, OracleResponse, StaticView, StepDecisionView, SubmitView, TableView } from './api/model';
import type { GameActions, GameState } from './game';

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
}

const MENU_PROMPTS: Record<string, string> = {
  Init: 'Choose a starting action',
  Growth: 'Growth: choose an action',
  PlayCards: 'Play your cards',
  Fast: 'Fast: choose a power, or Done',
  Slow: 'Slow: choose a power, or Done',
  Invaders: 'Invader phase: resolve the next action',
  TimePasses: 'Time passes: answer your prompt',
};

/** The choice of what to do next, as a decision the decision panel can show. */
function menuDecision(table: TableView): DecisionView | null {
  if (table.result || table.menu.actions.length === 0) return null;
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
  picks: string[];
  /** The decision of the action being built, once the server has said what it needs next. */
  next: DecisionView | null;
  busy: boolean;
  notice: string | null;
  error: string | null;
  waitingNote: string | null;
}

const empty: Local = { table: null, staticView: null, action: null, picks: [], next: null, busy: false, notice: null, error: null, waitingNote: null };

export function useTable( tableId: string, token: string, onLeave: () => void ): [GameState, GameActions, TableExtra] {
  const [local, setLocal] = useState<Local>(empty);
  const latest = useRef(local);
  latest.current = local;
  const update = (patch: Partial<Local>) => {
    latest.current = { ...latest.current, ...patch };
    setLocal(latest.current);
  };

  /** Takes a table from the server as the newest truth. */
  const apply = async (table: TableView, patch: Partial<Local> = {}) => {
    update({ ...patch, table, busy: false });
    if (latest.current.staticView?.staticVersion !== table.staticVersion) {
      const loaded = await getTableStatic(tableId, token);
      if (loaded.ok) update({ staticView: loaded.value });
      else update({ error: loaded.message });
    }
  };

  const refresh = async () => {
    const loaded = await getTable(tableId, token);
    if (!loaded.ok) { update({ error: loaded.message }); return; }
    const before = latest.current.table;
    await apply(loaded.value);
    // Other seats acted while an action was being built: its next decision may be different now, so ask again (a pick that no longer fits is dropped).
    const s = latest.current;
    if (before && before.version !== loaded.value.version && s.action !== null && !s.busy) await advance(s.action, s.picks, true);
  };

  /** Asks what the picks so far need next. When the picks are the whole action, or the next decision is another spirit's, the action is submitted. */
  const advance = async (action: string, picks: string[], quiet = false): Promise<void> => {
    update({ busy: true, error: null, action, picks });
    const result = await stepTable(tableId, token, action, picks);
    if (!result.ok) { update({ busy: false, error: result.message }); return; }
    const step = result.value;
    if (step.outcome === 'Invalid') {
      const bad = step.badPick;
      if (bad === null || bad === undefined) { // the action itself is not there any more
        update({ busy: false, action: null, picks: [], next: null, notice: step.why ?? 'That action is not possible any more.' });
        return;
      }
      // A pick does not fit: keep the picks before it and ask again from there.
      update(quiet ? { notice: `Another spirit changed the game, so part of your action was undone: ${step.why ?? 'a pick no longer fits'}` } : { error: step.why ?? 'That does not fit.' });
      await advance(action, picks.slice(0, bad), quiet);
      return;
    }
    if (step.outcome === 'NeedsPick' && step.next && step.next.yours) {
      update({ busy: false, next: step.next.decision });
      return;
    }
    await submit(action, picks); // complete, or it goes on to another spirit's decision
  };

  const submit = async (action: string, picks: string[]): Promise<void> => {
    update({ busy: true, error: null });
    const version = latest.current.table?.version ?? 0;
    const result = await submitTable(tableId, token, version, action, picks);
    if (!result.ok) { update({ busy: false, error: result.message }); return; }
    const done = result.value;
    const clear = { action: null, picks: [], next: null };
    switch (done.outcome) {
      case 'Accepted':
        await apply(done.table, { ...clear, waitingNote: null });
        return;
      case 'WaitingForAnotherSpirit':
        await apply(done.table, { ...clear, waitingNote: waitingText(done, done.table) });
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
        if (optionId === 'Done') await submit(optionId, []);
        else await advance(optionId, []);
      } else {
        await advance(s.action, [...s.picks, optionId]);
      }
    },
    async undo() {
      const s = latest.current;
      if (s.busy || s.action === null) return;
      if (s.picks.length === 0) update({ action: null, next: null });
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
    picks: local.action !== null ? [local.action, ...local.picks] : [],
    staticVersion: table.staticVersion,
    view: table.game,
    decision,
    result: table.result,
    log: [],
  } : null;

  const state: GameState = {
    gameId: table?.gameId ?? null, checkpointVersion: table?.version ?? 0, picks: response?.picks ?? [], response,
    staticView: local.staticView, busy: local.busy, notice: local.notice, error: local.error,
  };
  const extra: TableExtra = {
    table,
    waiting: table !== null && decision === null && table.result === null,
    waitingNote: local.waitingNote,
    async answer(questionId, option) {
      update({ busy: true, error: null });
      const answered = await answerTable(tableId, token, questionId, option);
      if (answered.ok) await apply(answered.value);
      else update({ busy: false, error: answered.message });
    },
  };
  return [state, actions, extra];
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
