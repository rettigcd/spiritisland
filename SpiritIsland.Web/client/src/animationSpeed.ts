/** How fast what happens on the island is shown, chosen in the game's menu and remembered by the browser. */
export const SPEEDS = ['slow', 'normal', 'fast', 'off'] as const;
export type Speed = typeof SPEEDS[number];

/** What a duration at normal speed is multiplied by. */
export const FACTOR: Record<Speed, number> = { slow: 2, normal: 1, fast: 0.5, off: 0 };

const KEY = 'animationSpeed';

export function savedSpeed(): Speed {
  try { const saved = localStorage.getItem(KEY); return SPEEDS.find(s => s === saved) ?? 'normal'; } catch { return 'normal'; }
}

export function saveSpeed(speed: Speed) {
  try { localStorage.setItem(KEY, speed); } catch { /* it just is not remembered */ }
}

export const nextSpeed = (speed: Speed): Speed => SPEEDS[(SPEEDS.indexOf(speed) + 1) % SPEEDS.length]!;
