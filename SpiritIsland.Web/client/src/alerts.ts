import { useEffect, useRef } from 'preact/hooks';

/**
 * Tells a player that a question from another spirit's action is waiting for them while they are looking at something else (docs/web-multi-player):
 * the tab's title carries the number, and a short beep sounds when a new one arrives (the player can turn the sound off in the menu; it is
 * remembered in localStorage). A browser may refuse to play a sound before the page has been clicked: then there is just no sound.
 */
const SOUND_KEY = 'si:question-sound';
const BASE_TITLE = 'Spirit Island';

export function soundEnabled(): boolean {
  try { return localStorage.getItem(SOUND_KEY) !== 'off'; } catch { return true; }
}

export function setSoundEnabled(on: boolean) {
  try { localStorage.setItem(SOUND_KEY, on ? 'on' : 'off'); } catch { /* it just is not remembered */ }
}

function beep() {
  try {
    const context = new AudioContext();
    const oscillator = context.createOscillator();
    const volume = context.createGain();
    oscillator.frequency.value = 660;
    volume.gain.value = 0.05;
    oscillator.connect(volume);
    volume.connect(context.destination);
    oscillator.start();
    oscillator.stop(context.currentTime + 0.25);
    oscillator.onended = () => void context.close();
  } catch { /* no sound */ }
}

/** Keeps the tab title and the beep in step with how many questions are waiting. */
export function useQuestionAlerts(count: number) {
  const before = useRef(0);
  useEffect(() => {
    document.title = count > 0 ? `(${count}) Question for you - ${BASE_TITLE}` : BASE_TITLE;
    if (before.current < count && soundEnabled()) beep();
    before.current = count;
  }, [count]);
  useEffect(() => () => { document.title = BASE_TITLE; }, []);
}
