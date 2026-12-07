import { useEffect, useRef } from 'preact/hooks';
import { SPEEDS } from './animationSpeed';
import type { Speed } from './animationSpeed';
import type { CountStyle } from './countStyle';
import { ROTATION_STEPS } from './rotationStep';
import type { RotationStep } from './rotationStep';

const SPEED_LABEL: Record<Speed, string> = { slow: 'Slow', normal: 'Normal', fast: 'Fast', off: 'Off (no animation)' };

/** The game's options, in a dialog laid over the game (opened from the menu; closed with the button, Escape or a click outside it). */
export function OptionsDialog({ speed, onSpeed, landPictures, onLandPictures, countStyle, onCountStyle, rotationStep, onRotationStep, sound, onSound, onClose }: {
  sound?: boolean; onSound(on: boolean): void; // (the sound is for tables only: no sound given, no row)
  speed: Speed; onSpeed(speed: Speed): void; landPictures: boolean; onLandPictures(pictures: boolean): void;
  countStyle: CountStyle; onCountStyle(style: CountStyle): void; rotationStep: RotationStep; onRotationStep(step: RotationStep): void; onClose(): void;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const el = dialog.current;
    if (el && !el.open) el.showModal();
  }, []);
  return (
    <dialog ref={dialog} class="options-dialog" aria-label="Options" onClose={onClose} onClick={e => { if (e.target === dialog.current) onClose(); }}>
      <div class="log-head">
        <h2>Options</h2>
        <button type="button" class="dialog-close" aria-label="Close" title="Close" onClick={onClose}>
          <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round"><path d="M5 5l14 14M19 5L5 19" /></svg>
        </button>
      </div>
      <label class="option-row">Animation speed
        <select name="speed" value={speed} onChange={e => onSpeed(e.currentTarget.value as Speed)} title="How fast moves and invader actions are shown">
          {SPEEDS.map(s => <option key={s} value={s}>{SPEED_LABEL[s]}</option>)}
        </select>
      </label>
      <label class="option-row">Piece counts
        <select name="counts" value={countStyle} onChange={e => onCountStyle(e.currentTarget.value as CountStyle)} title="Show how many pieces are stacked as a number or as chips under the piece">
          <option value="numbers">Numbers (x2)</option>
          <option value="chips">Chips</option>
        </select>
      </label>
      <label class="option-row">Rotate buttons turn the board
        <select name="rotation" value={rotationStep} onChange={e => onRotationStep(Number(e.currentTarget.value) as RotationStep)} title="How many degrees each press of a rotate button turns the board">
          {ROTATION_STEPS.map(s => <option key={s} value={s}>{s} degrees</option>)}
        </select>
      </label>
      <label class="option-row">Land backgrounds
        <select name="lands" value={landPictures ? 'pictures' : 'flat'} onChange={e => onLandPictures(e.currentTarget.value === 'pictures')} title="Draw the lands with a picture of their terrain or in flat colours">
          <option value="pictures">Pictures</option>
          <option value="flat">Flat colours</option>
        </select>
      </label>
      {sound !== undefined && (
        <label class="option-row">Sound for questions
          <select name="sound" value={sound ? 'on' : 'off'} onChange={e => onSound(e.currentTarget.value === 'on')} title="A short beep when another spirit's action needs your answer">
            <option value="on">On</option>
            <option value="off">Off</option>
          </select>
        </label>
      )}
    </dialog>
  );
}
