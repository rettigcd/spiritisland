import type { LogLineView, SpaceView } from './api/model';
import type { Times } from './animationSpeed';

/**
 * What to show happening between two views of the board: pieces that went from one land to another, pieces that came or went, and lands the
 * invaders did something in. The two views say what changed; the new log lines say which of it was a move and what the invaders did.
 */
export type Change =
  | { kind: 'move'; image: string; from: string; to: string; count: number }
  | { kind: 'appear' | 'vanish'; image: string; space: string; count: number }
  | { kind: 'invader'; action: string; space: string; source?: string };

/**
 * The lines of `log` that were not in `previous`. The server sends the most recent lines only, so the old ones may have dropped off the front:
 * the new ones are what follows the longest end of `previous` that `log` starts with.
 */
export function newLines(previous: readonly LogLineView[], log: readonly LogLineView[]): readonly LogLineView[] {
  const same = (a: LogLineView, b: LogLineView) => a.kind === b.kind && a.text === b.text;
  for (let from = 0; from < previous.length; ++from) {
    const kept = previous.length - from;
    if (kept <= log.length && previous.slice(from).every((line, i) => same(line, log[i]!))) return log.slice(kept);
  }
  return previous.length === 0 ? log : [];
}

/** How many of each picture's pieces are in each land: key "land|image". */
function counts(spaces: readonly SpaceView[]): Map<string, number> {
  const result = new Map<string, number>();
  for (const space of spaces)
    for (const token of space.tokens) {
      const key = `${space.id}|${token.image}`;
      result.set(key, (result.get(key) ?? 0) + token.count);
    }
  return result;
}

export function changesBetween(
  before: readonly SpaceView[], after: readonly SpaceView[], lines: readonly LogLineView[], adjacent: (a: string, b: string) => boolean,
): Change[] {
  const was = counts(before), is = counts(after);
  const delta = new Map<string, number>();
  for (const key of new Set([...was.keys(), ...is.keys()])) {
    const n = (is.get(key) ?? 0) - (was.get(key) ?? 0);
    if (n !== 0) delta.set(key, n);
  }
  const result: Change[] = [];
  const lost = (key: string) => Math.max(0, -(delta.get(key) ?? 0));
  const gained = (key: string) => Math.max(0, delta.get(key) ?? 0);
  const move = (image: string, from: string, to: string, most: number) => {
    const source = `${from}|${image}`, target = `${to}|${image}`;
    const count = Math.min(most, lost(source), gained(target));
    if (count <= 0) return;
    delta.set(source, delta.get(source)! + count);
    delta.set(target, delta.get(target)! - count);
    result.push({ kind: 'move', image, from, to, count });
  };

  // First the moves the log names. Then, only when there is nothing new in the log at all (a pick of an action still being built logs nothing
  // yet), a loss and a gain of the same piece in neighbouring lands are taken to be a move. With log lines they are not: a town destroyed in a
  // ravage and a town built next door are two separate things, however alike.
  for (const line of lines)
    if (line.move?.from && line.move.to) move(line.move.image, line.move.from, line.move.to, Number(line.move.count));
  for (const [source, n] of lines.length === 0 ? [...delta] : []) {
    if (n >= 0) continue;
    const [from, image] = source.split('|') as [string, string];
    for (const target of [...delta.keys()]) {
      const [to, other] = target.split('|') as [string, string];
      if (other === image && adjacent(from, to)) move(image, from, to, lost(source));
    }
  }
  for (const [key, n] of delta) {
    if (n === 0) continue;
    const [space, image] = key.split('|') as [string, string];
    result.push({ kind: n > 0 ? 'appear' : 'vanish', image, space, count: Math.abs(n) });
  }
  for (const line of lines)
    if (line.invader) result.push({ kind: 'invader', action: line.invader.action, space: line.invader.space, source: line.invader.source ?? undefined });
  return result;
}

export interface Point { x: number; y: number }

/** What the board needs to know about a land to show something happening there. */
export interface Land { id: string; terrain: string; corners: readonly Point[]; adjacent: readonly string[] }

/**
 * One thing to show: when it starts (ms from now), how long it lasts, and where. 'emerge' is an invader being built or explored: it grows out of
 * where it came from. 'land' marks the land the invaders are acting in. Positions are the island's coordinates as the server sent them.
 */
export interface Step {
  kind: 'move' | 'emerge' | 'appear' | 'vanish' | 'land';
  space: string;
  image: string;
  action: string;
  count: number;
  from: Point;
  to: Point;
  delay: number;
  duration: number;
}

const SETTLEMENTS = ['City', 'Town']; // what explorers set out from
const INVADERS = [...SETTLEMENTS, 'Explorer'];

const centre = (land: Land): Point => ({
  x: land.corners.reduce((sum, c) => sum + c.x, 0) / land.corners.length,
  y: land.corners.reduce((sum, c) => sum + c.y, 0) / land.corners.length,
});

/** Where the first of these pieces stands in a land. */
function standing(spaces: readonly SpaceView[], space: string, images: readonly string[]): Point | null {
  const tokens = spaces.find(s => s.id === space)?.tokens ?? [];
  for (const image of images) {
    const token = tokens.find(t => t.image === image);
    if (token) return { x: token.x, y: token.y };
  }
  return null;
}

/**
 * Where an explorer comes from, as the log named it: the ocean (its middle), or the land with the town or city. When the log does not say (a game
 * saved before it did) it is worked out: a town or city in the land itself or a neighbouring one, otherwise the neighbouring ocean.
 */
function exploredFrom(before: readonly SpaceView[], land: Land, lands: ReadonlyMap<string, Land>, source?: string): Point | null {
  const named = source ? lands.get(source) : undefined;
  if (named) return /ocean/i.test(named.terrain) ? centre(named) : standing(before, named.id, SETTLEMENTS) ?? centre(named);
  for (const id of [land.id, ...land.adjacent]) {
    const found = standing(before, id, SETTLEMENTS);
    if (found) return found;
  }
  const ocean = land.adjacent.map(id => lands.get(id)).find(l => l && /ocean/i.test(l.terrain));
  return ocean ? centre(ocean) : null;
}

/**
 * When and where to show the changes. What the invaders did is shown one land's action after another, in the order it happened, each with the
 * pieces it brought or removed; everything else starts at once (moves just after one another).
 */
export function schedule(before: readonly SpaceView[], after: readonly SpaceView[], changes: readonly Change[], geometry: readonly Land[], times: Times): Step[] {
  const lands = new Map(geometry.map(g => [g.id, g]));
  const actions = changes.filter((c): c is Extract<Change, { kind: 'invader' }> => c.kind === 'invader' && lands.has(c.space));
  const steps: Step[] = [];
  const actionAt = (space: string, action: string) => actions.findIndex(a => a.space === space && a.action === action);

  actions.forEach((a, i) => {
    const at = centre(lands.get(a.space)!);
    steps.push({ kind: 'land', space: a.space, image: '', action: a.action, count: 0, from: at, to: at, delay: i * times.invader, duration: times.invader });
  });

  let moves = 0;
  for (const change of changes) {
    if (change.kind === 'invader') continue;
    const space = change.kind === 'move' ? change.to : change.space;
    const land = lands.get(space);
    if (!land || (change.kind === 'move' && !lands.has(change.from))) continue;
    const { image, count } = change;
    const there = standing(change.kind === 'vanish' ? before : after, space, [image]) ?? centre(land);
    const step = { space, image, count, action: '', from: there, to: there, duration: times.piece };

    if (change.kind === 'move') {
      steps.push({ ...step, kind: 'move', from: standing(before, change.from, [image]) ?? centre(lands.get(change.from)!), delay: moves++ * times.moveGap });
      continue;
    }
    // which of the invaders' actions in this land brought or removed it
    const built = change.kind === 'appear' && SETTLEMENTS.includes(image) ? actionAt(space, 'build') : -1;
    const explored = change.kind === 'appear' && image === 'Explorer' ? actionAt(space, 'explore') : -1;
    const cause = 0 <= built ? built : 0 <= explored ? explored : actionAt(space, 'ravage');
    const delay = 0 <= cause ? cause * times.invader : 0;
    const source = 0 <= built ? standing(before, space, INVADERS) : 0 <= explored ? exploredFrom(before, land, lands, actions[explored]?.source) : null;
    steps.push(source ? { ...step, kind: 'emerge', from: source, delay } : { ...step, kind: change.kind, delay });
  }
  return steps;
}
