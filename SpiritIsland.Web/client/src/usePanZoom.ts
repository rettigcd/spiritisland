import { useEffect, useRef, useState } from 'preact/hooks';

export interface Box { x: number; y: number; width: number; height: number }

const MIN_ZOOM = 0.5, MAX_ZOOM = 6; // below 1 shows more than the part fitted (the neighbouring boards)
const DRAG_PX = 5; // a press that moves less than this is a click

/**
 * Pan and zoom of an SVG: drag its background to move, the wheel or two fingers to zoom. `base` is what is shown unmoved; `box` is what to
 * show now. It starts again when `resetKey` changes. A drag that moved does not also click what was under it.
 */
export function usePanZoom(svg: { current: SVGSVGElement | null }, base: Box, resetKey: string, locked = false) {
  const [view, setView] = useState({ zoom: 1, dx: 0, dy: 0 }); // dx, dy: how far the middle shown is from the base's middle
  useEffect(() => setView({ zoom: 1, dx: 0, dy: 0 }), [resetKey]);
  const width = base.width / view.zoom, height = base.height / view.zoom;
  const box: Box = { x: base.x + base.width / 2 + view.dx - width / 2, y: base.y + base.height / 2 + view.dy - height / 2, width, height };

  const pointers = useRef(new Map<number, { x: number; y: number }>());
  const start = useRef<{ x: number; y: number } | null>(null);
  const moved = useRef(false);

  const toSvg = (x: number, y: number) => {
    const matrix = svg.current?.getScreenCTM();
    if (!matrix) return null;
    const point = svg.current!.createSVGPoint();
    point.x = x;
    point.y = y;
    return point.matrixTransform(matrix.inverse());
  };
  /** Moves by screen pixels and zooms by a factor, keeping what is under (x, y) where it is. */
  const change = (x: number, y: number, factor: number, panX: number, panY: number) => {
    const at = toSvg(x, y);
    const unit = 1 / (svg.current?.getScreenCTM()?.a || 1); // island units per screen pixel
    setView(v => {
      const zoom = Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, v.zoom * factor));
      const kept = v.zoom / zoom;
      const middleX = base.x + base.width / 2, middleY = base.y + base.height / 2;
      let cx = middleX + v.dx, cy = middleY + v.dy;
      if (at) { cx = at.x + (cx - at.x) * kept; cy = at.y + (cy - at.y) * kept; }
      cx -= panX * unit;
      cy -= panY * unit;
      const clamp = (n: number, reach: number) => Math.min(reach, Math.max(-reach, n)); // the middle stays over the island
      return { zoom, dx: clamp(cx - middleX, base.width), dy: clamp(cy - middleY, base.height) };
    });
  };

  // (added by hand: the wheel must be able to stop the page from scrolling, so its listener cannot be passive)
  const wheel = useRef<(e: WheelEvent) => void>(() => {});
  wheel.current = e => { e.preventDefault(); if (locked) return; change(e.clientX, e.clientY, Math.exp(-e.deltaY * (e.deltaMode === 1 ? 0.05 : 0.0015)), 0, 0); };
  useEffect(() => {
    const el = svg.current;
    if (!el) return;
    const on = (e: WheelEvent) => wheel.current(e);
    el.addEventListener('wheel', on, { passive: false });
    return () => el.removeEventListener('wheel', on);
  }, []);

  const end = (e: PointerEvent) => {
    pointers.current.delete(e.pointerId);
    if (pointers.current.size === 0) start.current = null;
  };

  return {
    box,
    changed: view.zoom !== 1 || view.dx !== 0 || view.dy !== 0,
    reset: () => { if (!locked) setView({ zoom: 1, dx: 0, dy: 0 }); },
    onPointerDown(e: PointerEvent) {
      if (locked) return;
      if (e.pointerType === 'mouse' && e.button !== 0) return;
      if (pointers.current.size === 0) { moved.current = false; start.current = { x: e.clientX, y: e.clientY }; }
      pointers.current.set(e.pointerId, { x: e.clientX, y: e.clientY });
    },
    onPointerMove(e: PointerEvent) {
      if (locked) return;
      const was = pointers.current.get(e.pointerId);
      if (!was) return;
      if (e.pointerType === 'mouse' && e.buttons === 0) { end(e); return; } // released outside, before it became a drag
      const now = { x: e.clientX, y: e.clientY };
      if (!moved.current) {
        if (pointers.current.size === 1 && start.current && Math.hypot(now.x - start.current.x, now.y - start.current.y) <= DRAG_PX) return;
        moved.current = true;
        try { svg.current?.setPointerCapture(e.pointerId); } catch { /* the pointer has already gone */ }
      }
      const others = [...pointers.current].filter(([id]) => id !== e.pointerId).map(([, p]) => p);
      pointers.current.set(e.pointerId, now);
      const other = others[0];
      if (!other) { change(now.x, now.y, 1, now.x - was.x, now.y - was.y); return; }
      // two fingers: zoom by how far apart they went, about the point between them, and move with that point
      const apart = (p: { x: number; y: number }) => Math.hypot(p.x - other.x, p.y - other.y) || 1;
      change((was.x + other.x) / 2, (was.y + other.y) / 2, apart(now) / apart(was), (now.x - was.x) / 2, (now.y - was.y) / 2);
    },
    onPointerUp: end,
    onPointerCancel: end,
    onClickCapture(e: MouseEvent) {
      if (moved.current) { e.stopPropagation(); moved.current = false; }
    },
  };
}
