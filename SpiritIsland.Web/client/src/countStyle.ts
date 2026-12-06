/** How the number of pieces stacked in a land is shown: written (x2), or as poker chips under the piece. Chosen in the options, remembered by the browser. */
export const COUNT_STYLES = ['numbers', 'chips'] as const;
export type CountStyle = typeof COUNT_STYLES[number];

const KEY = 'pieceCounts';

export function savedCountStyle(): CountStyle {
  try { const saved = localStorage.getItem(KEY); return COUNT_STYLES.find(s => s === saved) ?? 'numbers'; } catch { return 'numbers'; }
}

export function saveCountStyle(style: CountStyle) {
  try { localStorage.setItem(KEY, style); } catch { /* it just is not remembered */ }
}

/**
 * The chips under a piece that stands for `count` of them: the piece is one, and each red chip is 5 more and each white chip 1 more.
 * 1 piece has none; 2 have a white chip; 6 have a red; 7 a red and a white.
 */
export function chipsFor(count: number): { red: number; white: number } {
  const extra = Math.max(0, count - 1);
  return { red: Math.floor(extra / 5), white: extra % 5 };
}
