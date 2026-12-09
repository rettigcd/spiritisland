import { useEffect, useRef } from 'preact/hooks';
import type { AdversaryLevelView } from './api/model';
import { resourceName } from './images';

/** An adversary's flag (artwork/flags/flag_<resource name>.png); "No adversary" has one too. */
export const flagUrl = (adversary: string | null | undefined) => `/img/flags/flag_${adversary ? resourceName(adversary) : 'no_adversary'}.png`;

/**
 * An adversary's rules at a level: its extra loss condition, then the escalation and each level up to the one played (all of them apply),
 * with the difficulty and the fear cards the highest one sets. `upTo` null shows every level, with none marked as played.
 */
export function AdversaryRules({ lossCondition, levels, upTo }: { lossCondition?: string | null; levels: readonly AdversaryLevelView[]; upTo: number | null }) {
  const shown = upTo === null ? levels : levels.filter(l => l.level <= upTo);
  const top = upTo === null ? null : shown[shown.length - 1];
  return (
    <div class="adversary-rules">
      {top && (
        <p class="adversary-summary">
          Difficulty <strong>{top.difficulty}</strong>
          <span class="muted"> · fear cards {top.fearCards.join(' / ')}</span>
        </p>
      )}
      {lossCondition && (
        <section class="adversary-loss">
          <h4>Additional loss condition</h4>
          <p>{lossCondition}</p>
        </section>
      )}
      <ol class="adversary-levels">
        {shown.map(l => (
          <li key={l.level}>
            <h4>{l.level === 0 ? 'Escalation' : `Level ${l.level}`}: {l.title}</h4>
            {l.description.trim() && <p>{l.description.trim()}</p>}
          </li>
        ))}
      </ol>
    </div>
  );
}

/** The adversary being played and its rules, in a dialog over the game (closed with the button, Escape or a click outside it). */
export function AdversaryDialog({ name, level, lossCondition, levels, onClose }: {
  name: string; level: number; lossCondition?: string | null; levels: readonly AdversaryLevelView[]; onClose(): void;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const el = dialog.current;
    if (el && !el.open) el.showModal();
  }, []);
  return (
    <dialog ref={dialog} class="rules-dialog adversary-dialog" aria-label={`${name}, level ${level}`} onClose={onClose}
      onClick={e => { if (e.target === dialog.current) onClose(); }}>
      <div class="log-head">
        <h2><img class="adversary-flag" src={flagUrl(name)} alt="" /> {name} <span class="muted">level {level}</span></h2>
        <button type="button" onClick={onClose}>Close</button>
      </div>
      <AdversaryRules lossCondition={lossCondition} levels={levels} upTo={level} />
    </dialog>
  );
}
