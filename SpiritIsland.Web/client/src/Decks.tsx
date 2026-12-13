import { createPortal } from 'preact/compat';
import { useEffect, useLayoutEffect, useRef, useState } from 'preact/hooks';
import type { OptionView } from './api/model';

const DECKS = ['Minor', 'Major'] as const;
const DECK_W = 80, DECK_H = 108;
/** On a phone-sized screen (the narrow layout in style.css) the decks are drawn 40% smaller (`.deck` is scaled there), to leave room for the island. */
const NARROW = '(max-width: 900px)', NARROW_SCALE = 0.6;
const DRAG_PX = 5; // a press that moves less than this is a click
const KEY = 'deckPlaces';

type Place = { left: number; top: number };

function savedPlaces(): Partial<Record<string, Place>> {
  try { return JSON.parse(localStorage.getItem(KEY) ?? '{}') as Partial<Record<string, Place>>; } catch { return {}; }
}
const clamp = (n: number, low: number, high: number) => Math.max(low, Math.min(n, Math.max(low, high)));

let suppressClick = false; // the click that follows a drag is not a choice

/**
 * The Minor and Major power card decks, as the backs of their cards stacked on the table with the island: they float over the island's area, in the
 * bottom left to begin with. Until the game asks which deck to draw from, a deck can be picked up and put anywhere in that area (it stays where it is
 * left). While it asks they are ringed, stay where they are, and can be clicked, or dragged onto one of the spirit's card areas (In play, Hand, Discard).
 * Put inside the island's box, which is what they are placed in.
 */
export function Decks({ options, busy, onChoose }: { options: readonly OptionView[]; busy: boolean; onChoose(optionId: string): void }) {
  const area = useRef<HTMLDivElement>(null);
  const [size, setSize] = useState({ width: 0, height: 0 });
  const [places, setPlaces] = useState(savedPlaces);
  const [ghost, setGhost] = useState<{ x: number; y: number; deck: string } | null>(null);
  const optionOf = (deck: string) => options.find(o => o.target.kind === 'deck' && o.target.deck === deck);
  const [narrow, setNarrow] = useState(() => window.matchMedia(NARROW).matches);
  useEffect(() => {
    const query = window.matchMedia(NARROW);
    const onChange = () => setNarrow(query.matches);
    query.addEventListener('change', onChange);
    return () => query.removeEventListener('change', onChange);
  }, []);
  const scale = narrow ? NARROW_SCALE : 1;
  const deckW = DECK_W * scale, deckH = DECK_H * scale; // the room a deck takes, as drawn

  useLayoutEffect(() => {
    const el = area.current;
    if (!el) return;
    const measure = () => setSize({ width: el.clientWidth, height: el.clientHeight });
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(el);
    return () => observer.disconnect();
  }, []);

  const placeOf = (deck: string): Place => {
    const index = DECKS.indexOf(deck as typeof DECKS[number]);
    const place = places[deck] ?? { left: 12 + index * (deckW + 10), top: size.height - deckH - 16 };
    return { left: clamp(place.left, 0, size.width - deckW), top: clamp(place.top, 0, size.height - deckH) }; // (always inside the box, as it is resized)
  };

  /** Picks the deck up and puts it down somewhere else in the island's box. */
  const move = (deck: string) => (e: PointerEvent) => {
    if (e.button !== 0 && e.pointerType === 'mouse') return;
    const el = e.currentTarget as HTMLElement;
    el.setPointerCapture(e.pointerId);
    const start = { x: e.clientX, y: e.clientY, ...placeOf(deck) };
    let next: Place | null = null;
    const onMove = (ev: PointerEvent) => {
      next = {
        left: clamp(start.left + ev.clientX - start.x, 0, size.width - deckW),
        top: clamp(start.top + ev.clientY - start.y, 0, size.height - deckH),
      };
      setPlaces(p => ({ ...p, [deck]: next! }));
    };
    const stop = () => {
      el.removeEventListener('pointermove', onMove);
      el.removeEventListener('pointerup', stop);
      el.removeEventListener('pointercancel', stop);
      if (next) { try { localStorage.setItem(KEY, JSON.stringify({ ...places, [deck]: next })); } catch { /* it is not remembered */ } }
    };
    el.addEventListener('pointermove', onMove);
    el.addEventListener('pointerup', stop);
    el.addEventListener('pointercancel', stop);
  };

  /** A deck that may be chosen: click it, or press, move and let go on one of the spirit's card areas. */
  const choose = (deck: string, option: OptionView) => (e: PointerEvent) => {
    if (busy || (e.button !== 0 && e.pointerType === 'mouse')) return;
    const start = { x: e.clientX, y: e.clientY };
    let moved = false;
    let panel: Element | null = null;
    const onMove = (ev: PointerEvent) => {
      if (!moved && Math.hypot(ev.clientX - start.x, ev.clientY - start.y) <= DRAG_PX) return;
      moved = true;
      setGhost({ x: ev.clientX, y: ev.clientY, deck });
      const over = document.elementFromPoint(ev.clientX, ev.clientY)?.closest('.spirit .zone[data-drop-zone]') ?? null; // (a card area, not the rest of the panel)
      if (over !== panel) { panel?.classList.remove('deck-over'); over?.classList.add('deck-over'); panel = over; }
    };
    const end = (ev: PointerEvent) => {
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', end);
      window.removeEventListener('pointercancel', end);
      panel?.classList.remove('deck-over');
      setGhost(null);
      if (moved && ev.type === 'pointerup' && panel) onChoose(option.id);
      if (moved) suppressClick = true;
    };
    window.addEventListener('pointermove', onMove);
    window.addEventListener('pointerup', end);
    window.addEventListener('pointercancel', end);
  };

  return (
    <div class="decks" ref={area}>
      {0 < size.width && DECKS.map(deck => {
        const option = optionOf(deck);
        const { left, top } = placeOf(deck);
        const picture = (
          <span class="deck-stack" aria-hidden="true">
            <img src={`/img/cards/card_${deck.toLowerCase()}_back.png`} alt="" draggable={false} width={72} height={100} />
            <img src={`/img/cards/card_${deck.toLowerCase()}_back.png`} alt="" draggable={false} width={72} height={100} />
            <img src={`/img/cards/card_${deck.toLowerCase()}_back.png`} alt="" draggable={false} width={72} height={100} />
            <span class="deck-name">{deck}</span>
          </span>
        );
        const style = { left: `${left}px`, top: `${top}px` };
        return option
          ? <button key={deck} type="button" class="deck selectable" style={style} disabled={busy} title={`Draw from the ${deck} deck: click, or drag onto a card area of your spirit`} aria-label={`${deck} deck`}
              onPointerDown={choose(deck, option)} onClick={() => { if (suppressClick) suppressClick = false; else onChoose(option.id); }}>{picture}</button>
          : <div key={deck} class="deck movable" style={style} role="img" aria-label={`${deck} power card deck`} title={`${deck} power card deck: drag to move it`} onPointerDown={move(deck)}>{picture}</div>;
      })}
      {ghost && createPortal( // on the page itself: inside .decks (its own stacking context, below the spirit panel) the card would vanish behind the panel
        <span class="deck-ghost" style={{ left: `${ghost.x}px`, top: `${ghost.y}px` }}>
          <img src={`/img/cards/card_${ghost.deck.toLowerCase()}_back.png`} alt="" width={72} height={100} />
          <span class="deck-name">{ghost.deck}</span>
        </span>,
        document.body)}
    </div>
  );
}

/**
 * Asks before drawing from a deck, because it can't be undone: the cards drawn are seen. The deck is shown big, with its name, so a player who
 * meant the other one sees it here; the other deck is one click away.
 */
export function ConfirmDeck({ options, deck, onDraw, onCancel }: { options: readonly OptionView[]; deck: string; onDraw(optionId: string): void; onCancel(): void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const el = dialog.current;
    if (el && !el.open) el.showModal();
  }, []);
  const optionOf = (name: string) => options.find(o => o.target.kind === 'deck' && o.target.deck === name);
  const chosen = optionOf(deck);
  const other = DECKS.find(d => d !== deck && optionOf(d));
  if (!chosen) return null;
  return (
    <dialog ref={dialog} class="confirm-deck" aria-label={`Draw from the ${deck} deck?`} onCancel={e => { e.preventDefault(); onCancel(); }}>
      <h2>Draw from the <strong class={`deck-word ${deck.toLowerCase()}`}>{deck}</strong> deck?</h2>
      <div class="confirm-deck-card">
        <img src={`/img/cards/card_${deck.toLowerCase()}_back.png`} alt="" />
        <span class="deck-name">{deck}</span>
      </div>
      <p class="muted">You will see the cards you draw, so this can't be undone.</p>
      <div class="confirm-deck-actions">
        <button type="button" class="primary" autofocus onClick={() => onDraw(chosen.id)}>Draw {deck} cards</button>
        {other && <button type="button" onClick={() => onDraw(optionOf(other)!.id)}>Draw {other} cards instead</button>}
        <button type="button" onClick={onCancel}>Cancel</button>
      </div>
    </dialog>
  );
}
