import { useState } from 'preact/hooks';

/** A size the player can drag: the width of the right-hand column, or the height of the choices under the island. Remembered by the browser. */
export interface SizeSetting { key: string; initial: number; min: number; max: number }
export const SIDE_WIDTH: SizeSetting = { key: 'sideWidth', initial: 440, min: 240, max: 900 };
export const CHOICES_HEIGHT: SizeSetting = { key: 'choicesHeight', initial: 220, min: 80, max: 700 };

const clamp = (s: SizeSetting, n: number) => Math.min(s.max, Math.max(s.min, Math.round(n)));

export function useStoredSize(setting: SizeSetting): [number, (size: number) => void] {
  const [size, setSize] = useState(() => {
    try { const saved = Number(localStorage.getItem(setting.key)); return saved ? clamp(setting, saved) : setting.initial; } catch { return setting.initial; }
  });
  const set = (n: number) => {
    const next = clamp(setting, n);
    setSize(next);
    try { localStorage.setItem(setting.key, String(next)); } catch { /* the size just isn't remembered */ }
  };
  return [size, set];
}

/**
 * The handle in front of the part being sized: left of the right-hand column (axis x) or above the choices (axis y). Dragging it towards that part
 * makes it smaller. Arrow keys move it too, and a double click puts it back.
 */
export function Resizer({ axis, setting, size, label, onResize }: { axis: 'x' | 'y'; setting: SizeSetting; size: number; label: string; onResize(size: number): void }) {
  const [drag, setDrag] = useState<{ start: number; startSize: number } | null>(null);
  const at = (e: PointerEvent) => axis === 'x' ? e.clientX : e.clientY;
  const [grow, shrink] = axis === 'x' ? ['ArrowLeft', 'ArrowRight'] : ['ArrowUp', 'ArrowDown'];
  return (
    <div
      class={`resizer resizer-${axis} ${drag ? 'resizing' : ''}`} role="separator" aria-orientation={axis === 'x' ? 'vertical' : 'horizontal'} aria-label={label}
      aria-valuenow={size} aria-valuemin={setting.min} aria-valuemax={setting.max} tabIndex={0} title="Drag to resize (double-click to reset)"
      onPointerDown={e => { e.preventDefault(); (e.currentTarget as Element).setPointerCapture(e.pointerId); setDrag({ start: at(e), startSize: size }); }}
      onPointerMove={e => { if (drag) onResize(drag.startSize - (at(e) - drag.start)); }}
      onPointerUp={() => setDrag(null)}
      onPointerCancel={() => setDrag(null)}
      onDblClick={() => onResize(setting.initial)}
      onKeyDown={e => {
        if (e.key === grow) { onResize(size + 20); e.preventDefault(); }
        else if (e.key === shrink) { onResize(size - 20); e.preventDefault(); }
      }}
    />
  );
}
