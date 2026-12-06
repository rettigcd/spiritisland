/** How fast what happens on the island is shown, chosen in the game's menu and remembered by the browser. */
export const SPEEDS = ['slow', 'normal', 'fast', 'off'] as const;
export type Speed = typeof SPEEDS[number];

/** How long things take at each speed, in milliseconds. */
export interface Times {
  /** A piece moving, appearing or vanishing. */
  piece: number;
  /** What the invaders do in one land: explore, build or ravage. They are shown one after another. */
  invader: number;
  /** Between one move and the next, when several happen at once. */
  moveGap: number;
}

export const TIMES: Record<Exclude<Speed, 'off'>, Times> = {
  fast: { piece: 700, invader: 900, moveGap: 90 },
  normal: { piece: 1400, invader: 1800, moveGap: 180 },
  slow: { piece: 2800, invader: 3600, moveGap: 360 },
};

const KEY = 'animationSpeed';

export function savedSpeed(): Speed {
  try { const saved = localStorage.getItem(KEY); return SPEEDS.find(s => s === saved) ?? 'normal'; } catch { return 'normal'; }
}

export function saveSpeed(speed: Speed) {
  try { localStorage.setItem(KEY, speed); } catch { /* it just is not remembered */ }
}

export const nextSpeed = (speed: Speed): Speed => SPEEDS[(SPEEDS.indexOf(speed) + 1) % SPEEDS.length]!;
