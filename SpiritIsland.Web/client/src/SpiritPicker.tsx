import { useState } from 'preact/hooks';
import { badgeUrl } from './images';

/**
 * Choosing a spirit by its picture, as the MAUI app does: the chosen spirit's badge and name, and under it, while open, a grid of every spirit's
 * badge (the ones played recently first, in a row of their own). Picking one closes the grid. A spirit in `taken` can't be picked, and `random`
 * adds a choice that is no spirit in particular (its value).
 */
export function SpiritPicker({ spirits, recent = [], value, onChange, taken, random, disabled }: {
  spirits: readonly string[];
  recent?: readonly string[];
  value: string;
  onChange(spirit: string): void;
  taken?: ReadonlySet<string>;
  random?: string;
  disabled?: boolean;
}) {
  const [open, setOpen] = useState(!value);
  const recentShown = recent.filter(s => spirits.includes(s));
  const pick = (spirit: string) => { onChange(spirit); setOpen(false); };
  const tile = (spirit: string) => {
    const isTaken = taken?.has(spirit) && spirit !== value;
    return (
      <li key={spirit}>
        <button type="button" class={spirit === value ? 'spirit-tile chosen' : 'spirit-tile'} disabled={disabled || isTaken}
          aria-pressed={spirit === value} title={isTaken ? `${spirit} (taken)` : spirit} onClick={() => pick(spirit)}>
          <img src={badgeUrl(spirit)} alt="" loading="lazy" decoding="async" onError={e => { e.currentTarget.style.visibility = 'hidden'; }} />
          <span>{spirit}</span>
        </button>
      </li>
    );
  };
  const chosenLabel = value === random ? 'Random' : value;

  return (
    <div class="spirit-picker">
      <button type="button" class="spirit-chosen" aria-expanded={open} disabled={disabled} onClick={() => setOpen(o => !o)}>
        {value && value !== random
          ? <img src={badgeUrl(value)} alt="" onError={e => { e.currentTarget.style.visibility = 'hidden'; }} />
          : <span class="spirit-chosen-none" aria-hidden="true">?</span>}
        <span>{value ? chosenLabel : '(choose a spirit)'}</span>
        <span class="muted">{open ? '▴' : '▾'}</span>
      </button>
      {open && (
        <div class="spirit-grid-box">
          {random && (
            <ul class="spirit-grid">
              <li>
                <button type="button" class={value === random ? 'spirit-tile chosen' : 'spirit-tile'} disabled={disabled} aria-pressed={value === random} onClick={() => pick(random)}>
                  <span class="spirit-chosen-none" aria-hidden="true">?</span>
                  <span>Random</span>
                </button>
              </li>
            </ul>
          )}
          {recentShown.length > 0 && <><h4>Recent</h4><ul class="spirit-grid">{recentShown.map(tile)}</ul></>}
          <h4>{recentShown.length > 0 ? 'All spirits' : 'Spirits'}</h4>
          <ul class="spirit-grid">{spirits.map(tile)}</ul>
        </div>
      )}
    </div>
  );
}
