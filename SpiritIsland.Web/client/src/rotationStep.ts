/** How far the board's rotate buttons turn it with each press, in degrees: chosen in the options, remembered by the browser. */
export const ROTATION_STEPS = [30, 60, 90] as const;
export type RotationStep = typeof ROTATION_STEPS[number];

const KEY = 'rotationStep';

export function savedRotationStep(): RotationStep {
  try { const saved = Number(localStorage.getItem(KEY)); return ROTATION_STEPS.find(s => s === saved) ?? 60; } catch { return 60; }
}

export function saveRotationStep(step: RotationStep) {
  try { localStorage.setItem(KEY, String(step)); } catch { /* it just is not remembered */ }
}
