import { useEffect, useRef, useState } from 'preact/hooks';
import type { LogLineView, LogNoticeView } from './api/model';
import { BlightCard, CommandBeastsCard, FearCard } from './bigCards';

const keyOf = (n: LogNoticeView) => `${n.title}
${n.body}`;
const storeKey = (who: string) => `si:acked:${who}`;
const MOST_KEPT = 200;

function read(who: string): string[] | null {
  try { const text = localStorage.getItem(storeKey(who)); return text === null ? null : JSON.parse(text) as string[]; } catch { return null; }
}
function write(who: string, keys: string[]) {
  try { localStorage.setItem(storeKey(who), JSON.stringify(keys.slice(-MOST_KEPT))); } catch { /* they are shown again after a refresh */ }
}

/**
 * Things the player has to read and acknowledge: a fear card, the island being blighted, Command the Beasts. They come in the log. `next` is the one
 * to show now (they go in order), `waiting` how many are behind it, and `acknowledge` puts it away for good. While there is one the island holds the
 * board as it was, so it is read before anything on the island moves.
 *
 * Which ones were acknowledged is kept by the browser for this player (`who`, null until the game has loaded), so a notice that came while the player
 * was away is shown when they come back. A game seen for the first time here shows nothing for what already happened: that is only marked as read.
 */
export function useNotices(who: string | null, log: readonly LogLineView[]): { next: LogNoticeView | null; waiting: number; acknowledge(): void } {
  const acked = useRef<{ who: string; keys: string[] } | null>(null);
  const [, redraw] = useState(0);

  const seen = new Set<string>();
  const all = log.flatMap(l => l.notice ? [l.notice] : []).filter(n => { const key = keyOf(n); if (seen.has(key)) return false; seen.add(key); return true; });

  if (who !== null && acked.current?.who !== who) {
    const kept = read(who);
    acked.current = { who, keys: kept ?? all.map(keyOf) }; // the first look at this game: all of it is old news
    if (kept === null) write(who, acked.current.keys);
  }
  const pending = who === null || acked.current === null ? [] : all.filter(n => !acked.current!.keys.includes(keyOf(n)));
  const next = pending[0] ?? null;
  return {
    next, waiting: Math.max(0, pending.length - 1),
    acknowledge() {
      if (!next || !acked.current) return;
      acked.current = { ...acked.current, keys: [...acked.current.keys, keyOf(next)] };
      write(acked.current.who, acked.current.keys);
      redraw(n => n + 1);
    },
  };
}

/**
 * The dialog for the notice to show now: it stays until OK is pressed (not Escape, not a click outside it). A fear card or a blight card is shown as
 * the card (as the desktop apps show it), with the title above it; its words stay for screen readers.
 */
export function NoticeDialog({ notice, waiting, onAcknowledge }: { notice: LogNoticeView; waiting: number; onAcknowledge(): void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const el = dialog.current;
    if (el && !el.open) el.showModal();
  });
  const card = notice.fear ? <div class="notice-card fear"><FearCard card={notice.fear} /></div>
    : notice.blight ? <div class="notice-card blight"><BlightCard card={notice.blight} /></div>
    : notice.commandTheBeasts ? <div class="notice-card beasts"><CommandBeastsCard stage={notice.commandTheBeasts} /></div>
    : null;
  return (
    <dialog ref={dialog} class={`notice-dialog${card ? ' with-card' : ''}`} aria-label={notice.title} onCancel={e => e.preventDefault()}>
      <h2>{notice.title}</h2>
      {card && (
        <div class="notice-stage">
          {card}
          <button type="button" class="notice-close" autofocus onClick={onAcknowledge} aria-label="Close" title="Close">
            <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round">
              <path d="M6 6l12 12M18 6L6 18" />
            </svg>
          </button>
        </div>
      )}
      <p class={card ? 'notice-body visually-hidden' : 'notice-body'}>{notice.body}</p>
      {card
        ? 0 < waiting && <p class="notice-more">{waiting} more</p>
        : (
          <div class="notice-actions">
            {0 < waiting && <span class="muted">{waiting} more</span>}
            <button type="button" autofocus onClick={onAcknowledge}>OK</button>
          </div>
        )}
    </dialog>
  );
}
