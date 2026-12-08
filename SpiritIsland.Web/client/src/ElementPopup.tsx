import { useLayoutEffect, useRef, useState } from 'preact/hooks';
import type { OptionView } from './api/model';
import { elementImageUrl } from './images';

/** The elements in the order the game lists them, so they come in the same order every time; "Any" last. */
const ORDER = ['Sun', 'Moon', 'Fire', 'Air', 'Water', 'Earth', 'Plant', 'Animal', 'Any'];
const WIDTH = 300;
const DRAG_PX = 5; // a press that moves less than this is a click

let lastPlace: { left: number; top: number } | null = null; // where the player left it, for the next choice of an element

const clamp = (n: number, low: number, high: number) => Math.max(low, Math.min(n, Math.max(low, high)));
const ownBadge = () => document.querySelector<HTMLElement>('.side .spirit-badge:not(.other)');
const over = (el: Element | null, x: number, y: number) => {
  const r = el?.getBoundingClientRect();
  return !!r && r.left <= x && x <= r.right && r.top <= y && y <= r.bottom;
};

/**
 * A choice of an element (to gain) as a row of the elements on offer, in a small window that floats over the game without blocking it: it can be moved
 * by its title, and is a little see-through. An element is chosen by clicking it, or by dragging it onto the spirit's badge. The choice's own buttons
 * are still below, as another way to choose.
 */
export function ElementPopup({ prompt, options, busy, onChoose }: { prompt: string; options: readonly OptionView[]; busy: boolean; onChoose(optionId: string): void }) {
  const box = useRef<HTMLDivElement>(null);
  const [place, setPlace] = useState(lastPlace ?? { left: 0, top: 0 });
  const [ghost, setGhost] = useState<{ x: number; y: number; element: string } | null>(null);
  const dragged = useRef(false); // the click that follows a drag is not a choice

  // First time: over the top middle of the island, clear of the spirit's badge.
  useLayoutEffect(() => {
    if (lastPlace) return;
    const island = document.querySelector('.island-wrap')?.getBoundingClientRect();
    const start = { left: (island ? island.left + island.width / 2 : window.innerWidth / 2) - WIDTH / 2, top: (island?.top ?? 0) + 56 };
    lastPlace = start;
    setPlace(start);
  }, []);

  const sorted = [...options].sort((a, b) => {
    const rank = (o: OptionView) => { const i = ORDER.indexOf(o.target.element ?? ''); return i < 0 ? ORDER.length : i; };
    return rank(a) - rank(b);
  });

  // ---- moving the window by its title
  const moveByTitle = (e: PointerEvent) => {
    if (e.button !== 0 && e.pointerType === 'mouse') return;
    const title = e.currentTarget as HTMLElement;
    title.setPointerCapture(e.pointerId);
    const start = { x: e.clientX, y: e.clientY, ...place };
    const move = (ev: PointerEvent) => {
      const height = box.current?.offsetHeight ?? 100;
      const next = {
        left: clamp(start.left + ev.clientX - start.x, 0, window.innerWidth - WIDTH),
        top: clamp(start.top + ev.clientY - start.y, 0, window.innerHeight - height),
      };
      lastPlace = next;
      setPlace(next);
    };
    const stop = () => { title.removeEventListener('pointermove', move); title.removeEventListener('pointerup', stop); title.removeEventListener('pointercancel', stop); };
    title.addEventListener('pointermove', move);
    title.addEventListener('pointerup', stop);
    title.addEventListener('pointercancel', stop);
  };

  // ---- an element: click to choose, or press, move and let go on the spirit's badge
  const pressElement = (option: OptionView) => (e: PointerEvent) => {
    if (busy || (e.button !== 0 && e.pointerType === 'mouse')) return;
    const element = option.target.element ?? '';
    const start = { x: e.clientX, y: e.clientY };
    dragged.current = false;
    const badge = ownBadge();
    const move = (ev: PointerEvent) => {
      if (!dragged.current && Math.hypot(ev.clientX - start.x, ev.clientY - start.y) <= DRAG_PX) return;
      dragged.current = true;
      setGhost({ x: ev.clientX, y: ev.clientY, element });
      badge?.classList.toggle('drop-over', over(badge, ev.clientX, ev.clientY));
    };
    const end = (ev: PointerEvent) => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', end);
      window.removeEventListener('pointercancel', end);
      badge?.classList.remove('drop-over');
      setGhost(null);
      if (dragged.current && ev.type === 'pointerup' && over(badge, ev.clientX, ev.clientY)) onChoose(option.id);
    };
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', end);
    window.addEventListener('pointercancel', end);
  };

  return (
    <div ref={box} class="element-popup" role="group" aria-label={prompt} style={{ left: `${place.left}px`, top: `${place.top}px`, width: `${WIDTH}px` }}>
      <div class="element-popup-title" onPointerDown={moveByTitle} title="Drag to move">{prompt}</div>
      <div class="element-popup-row">
        {sorted.map(option => (
          <button key={option.id} type="button" class="element-chip" disabled={busy} title={`${option.target.element}: click, or drag onto your spirit`}
            aria-label={option.target.element ?? option.label} onPointerDown={pressElement(option)} onClick={() => { if (!dragged.current) onChoose(option.id); dragged.current = false; }}>
            {option.target.element === 'Any'
              ? <span class="element-any">Any</span>
              : <img src={elementImageUrl(option.target.element ?? '')} alt="" draggable={false} width={40} height={40} />}
          </button>
        ))}
      </div>
      {ghost && <img class="element-ghost" src={elementImageUrl(ghost.element)} alt="" width={40} height={40} style={{ left: `${ghost.x}px`, top: `${ghost.y}px` }} />}
    </div>
  );
}
