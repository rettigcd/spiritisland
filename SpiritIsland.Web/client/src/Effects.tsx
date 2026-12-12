import { useEffect, useLayoutEffect, useRef, useState } from 'preact/hooks';
import type { LogLineView, SpaceGeometry, SpaceView } from './api/model';
import { savedSpeed, TIMES } from './animationSpeed';
import { changesBetween, newLines, schedule } from './changes';
import type { Point, Step } from './changes';
import { isPresence, PRESENCE_IMAGE, presenceHue, presenceImageUrl, tokenImageUrl } from './images';

/** One thing being shown on the board for a moment. */
export interface Effect extends Step { id: number; size: number }

const MOST = 40; // more changes than this at once (coming back after a long while) would only be noise

/**
 * What to animate: each time the board or the log changes, what happened since the last time. Nothing for the first look at a game. What comes
 * while earlier things are still being shown waits its turn. Each effect leaves the list when it is over.
 */
export function useEffects(spaces: readonly SpaceView[], log: readonly LogLineView[], geometry: readonly SpaceGeometry[]): Effect[] {
  const [effects, setEffects] = useState<Effect[]>([]);
  const last = useRef<{ spaces: readonly SpaceView[]; log: readonly LogLineView[] } | null>(null);
  const timers = useRef(new Set<number>());
  const nextId = useRef(0);
  const invadersUntil = useRef(0); // when the invader actions already waiting to be shown are over
  useEffect(() => () => timers.current.forEach(t => window.clearTimeout(t)), []);

  // (before the screen is drawn, so a piece that is still on its way is never seen at its destination first)
  useLayoutEffect(() => {
    const before = last.current;
    last.current = { spaces, log };
    const speed = savedSpeed();
    if (!before || speed === 'off' || window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) return;
    const land = new Map(geometry.map(g => [g.id, g]));
    // (a choice line says what was picked, not what happened: a pick that only logs its choice still counts as logging nothing)
    const happened = newLines(before.log, log).filter(l => l.kind !== 'choice');
    let changes = changesBetween(before.spaces, spaces, happened, (a, b) => land.get(a)?.adjacent.includes(b) ?? false);
    if (changes.length > MOST) changes = changes.filter(c => c.kind === 'invader');

    const steps = schedule(before.spaces, spaces, changes, geometry, TIMES[speed]);
    if (steps.length === 0) return;
    const now = performance.now();
    const invading = steps.some(s => s.kind === 'land');
    const wait = invading ? Math.max(0, invadersUntil.current - now) : 0;
    const added = steps.map(s => ({ ...s, id: nextId.current++, size: land.get(s.space)!.tokenSize, delay: wait + s.delay }));
    const finishes = now + Math.max(...added.map(e => e.delay + e.duration));
    if (invading) invadersUntil.current = finishes;
    setEffects(list => [...list, ...added]);
    for (const effect of added) {
      const timer = window.setTimeout(() => {
        timers.current.delete(timer);
        setEffects(list => list.filter(e => e.id !== effect.id));
      }, effect.delay + effect.duration);
      timers.current.add(timer);
    }
  }, [spaces, log.length, log[log.length - 1]?.text]);

  return effects;
}

/** The pieces still on their way, by "land|picture": they are left off the land until they get there. */
export function arriving(effects: readonly Effect[]): Map<string, number> {
  const result = new Map<string, number>();
  for (const e of effects)
    if (e.kind === 'move' || e.kind === 'emerge' || e.kind === 'appear') result.set(`${e.space}|${e.image}`, (result.get(`${e.space}|${e.image}`) ?? 0) + e.count);
  return result;
}

/** The effects, drawn over the island. `place` puts a point where the board shows it (it may be turned). */
export function EffectsLayer({ effects, geometry, place }: { effects: readonly Effect[]; geometry: readonly SpaceGeometry[]; place(p: Point): Point }) {
  return (
    <g class="effects" pointer-events="none">
      {effects.map(effect => {
        const timing = { animationDelay: `${effect.delay}ms`, animationDuration: `${effect.duration}ms` };
        if (effect.kind === 'land') {
          const space = geometry.find(g => g.id === effect.space);
          return space && <polygon key={effect.id} class={`fx fx-land fx-${effect.action}`} points={space.corners.map(place).map(c => `${c.x},${c.y}`).join(' ')} style={timing} />;
        }
        const to = place(effect.to), from = place(effect.from);
        const r = effect.size / 2;
        const url = isPresence(effect.image) ? presenceImageUrl(effect.image) ?? PRESENCE_IMAGE : tokenImageUrl(effect.image);
        const hue = isPresence(effect.image) && !presenceImageUrl(effect.image) ? `hue-rotate(${presenceHue(effect.image)}deg)` : undefined;
        const style = { ...timing, '--fx-x': `${from.x - to.x}px`, '--fx-y': `${from.y - to.y}px`, filter: hue };
        return (
          <g key={effect.id}>
            {effect.kind === 'appear' && <circle class="fx fx-appear" cx={to.x} cy={to.y} r={r * 1.2} stroke-width={r * 0.25} style={timing} />}
            <g class={`fx fx-${effect.kind === 'appear' ? 'arrive' : effect.kind}`} style={style}>
              {url ? <image href={url} x={to.x - r} y={to.y - r} width={r * 2} height={r * 2} /> : <circle cx={to.x} cy={to.y} r={r} fill="#888" />}
              {effect.count > 1 && <text class="fx-count" x={to.x + r} y={to.y - r * 0.6} font-size={r * 0.9} stroke-width={r * 0.25}>x{effect.count}</text>}
            </g>
          </g>
        );
      })}
    </g>
  );
}
