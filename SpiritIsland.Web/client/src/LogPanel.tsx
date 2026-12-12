import { useEffect, useRef, useState } from 'preact/hooks';
import type { LogLineView } from './api/model';

const SHOW_CHOICES = 'log.showChoices';

/**
 * What has happened in the game, oldest first, in a dialog laid over the game (opened from the menu, closed with the button,
 * Escape or a click outside it), kept scrolled to the newest line. The server decides what is shown (round and phase markers,
 * what the invaders did, blight, fear, presence destroyed, the end of the game) and sends the most recent lines. A line's kind
 * picks its colour; "choice" lines (each prompt and what was picked) are hidden unless "Show choices" is ticked (remembered).
 */
export function LogPanel({ log, onClose }: { log: readonly LogLineView[]; onClose(): void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const box = useRef<HTMLOListElement>(null);
  const [showChoices, setShowChoices] = useState(() => localStorage.getItem(SHOW_CHOICES) === '1');
  const lines = showChoices ? log : log.filter(l => l.kind !== 'choice');

  // The browser's own modal dialog: it blocks the page behind it and handles Escape and focus.
  useEffect(() => {
    const el = dialog.current;
    if (el && !el.open) el.showModal();
  }, []);

  // Show the newest line whenever the log grows (and when it opens).
  useEffect(() => {
    const el = box.current;
    if (el) el.scrollTop = el.scrollHeight;
  }, [lines.length]);

  return (
    <dialog
      ref={dialog} class="log" aria-label="Game log"
      onClose={onClose}
      onClick={e => { if (e.target === dialog.current) onClose(); }} // a click on the dimmed area outside the box
    >
      <div class="log-head">
        <h2>Log</h2>
        <label class="log-choices">
          <input type="checkbox" checked={showChoices} onChange={e => {
            const on = e.currentTarget.checked;
            setShowChoices(on);
            localStorage.setItem(SHOW_CHOICES, on ? '1' : '0');
          }} />
          Show choices
        </label>
        <button type="button" onClick={onClose}>Close</button>
      </div>
      <ol ref={box} class="log-lines">
        {lines.map((line, i) => (
          <li key={i} class={`log-${line.kind}`}>{line.text}</li>
        ))}
      </ol>
    </dialog>
  );
}
