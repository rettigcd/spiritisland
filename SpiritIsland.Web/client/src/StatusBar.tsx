import type { ComponentChildren } from 'preact';
import { useEffect, useRef, useState } from 'preact/hooks';
import type { AdversaryView, GameView, InvaderCardView } from './api/model';
import { AdversaryDialog, flagUrl } from './adversary';
import { BlightCard, HealthyBlightCard } from './bigCards';
import { InvaderCardBack, InvaderCardFace, invaderCardName } from './invaderCards';

/** The invader discard pile is hidden for now, to keep the status bar on one line; set this to show it again (left of the slots). */
const SHOW_DISCARD_PILE = false;

const TERROR_ICONS = ['', '/img/derived/icon_terror_level_one_tinted.png', '/img/icons/icon_terror_level_two.png', '/img/icons/icon_terror_level_three.png'];

/**
 * The state of the island, as pictures, as the desktop apps show it: the fear pool and the fear cards earned, the terror level, the
 * blight on the blight card and the card itself, the adversary's flag, then the invader discard pile, the invader cards in their slots and the deck (with the
 * stage of its next card). The blight card and the flag open a dialog. Whatever else is passed goes at the far right of the same line.
 */
export function StatusBar({ view, adversary, children }: { view: GameView; adversary?: AdversaryView | null; children?: ComponentChildren }) {
  const { fear, blight, invaders } = view;
  const [open, setOpen] = useState<'blight' | 'adversary' | null>(null);
  const terror = Math.min(fear.terrorLevel, 3);
  const toNext = fear.terrorLevel < 3
    ? `${fear.cardsToNextTerrorLevel} more fear ${fear.cardsToNextTerrorLevel === 1 ? 'card' : 'cards'} to earn before terror level ${fear.terrorLevel + 1}`
    : `${fear.cardsToNextTerrorLevel} more fear ${fear.cardsToNextTerrorLevel === 1 ? 'card' : 'cards'} to earn for a fear victory`;
  const lastDiscard = invaders.discards[invaders.discards.length - 1];

  return (
    <header class="status">
      <span class="status-group" aria-label="Fear">
        <Piece src="/img/pieces/piece_fear.png" title={`Fear in the pool: ${fear.fearPool} of the ${fear.fearPoolMax} that earn the next fear card`}>
          {fear.fearPool}<span class="status-of">/{fear.fearPoolMax}</span>
        </Piece>
        <span class={`status-card fear-back${fear.earnedCardsPending === 0 ? ' none' : ''}`}
          title={`Fear cards earned, waiting to be revealed in the Invader Phase: ${fear.earnedCardsPending}`}>
          <img src="/img/cards/card_fear_back.png" alt="Fear cards earned" />
          <span class="status-count">{fear.earnedCardsPending}</span>
        </span>
        <span class="status-terror" title={fear.terrorLevel > 3 ? 'Fear victory' : `Terror level ${fear.terrorLevel}: ${toNext}`}>
          {terror > 0 && <img src={TERROR_ICONS[terror]} alt={`Terror level ${fear.terrorLevel}`} />}
          <span class="status-small">{fear.terrorLevel > 3 ? 'victory' : `${fear.cardsToNextTerrorLevel} to ${fear.terrorLevel < 3 ? `TL${fear.terrorLevel + 1}` : 'win'}`}</span>
        </span>
      </span>

      <span class="status-group" aria-label="Blight">
        <Piece class="blight" src="/img/pieces/piece_blight.png" title={`Blight left on the blight card: ${blight.blightRemainingOnCard}`}>{blight.blightRemainingOnCard}</Piece>
        <button type="button" class="status-card blight-thumb" onClick={() => setOpen('blight')}
          title={blight.flipped ? `Blight card: ${blight.flipped.name} (click to read it)` : 'Blight card: Healthy Island (click to read it)'}>
          {blight.flipped ? <BlightCard card={blight.flipped} /> : <HealthyBlightCard />}
        </button>
      </span>

      {adversary && (
        <button type="button" class="status-flag" onClick={() => setOpen('adversary')} title={`${adversary.name}, level ${adversary.level} (click for its rules)`}>
          <img src={flagUrl(adversary.name)} alt={`${adversary.name}, level ${adversary.level}`} />
          <span class="status-count">{adversary.level}</span>
        </button>
      )}

      <span class="status-group invader-slots" aria-label="Invader cards">
        {SHOW_DISCARD_PILE && <span class="inv-slot">
          <span class="inv-name">Discard</span>
          <span class="inv-cards discard" title={lastDiscard ? `Discarded: ${invaders.discards.map(invaderCardName).join(', ')}` : 'No invader cards discarded yet'}>
            {lastDiscard ? <Discarded card={lastDiscard} /> : <span class="status-invader empty sideways" />}
            {invaders.discards.length > 1 && <span class="status-count">{invaders.discards.length}</span>}
          </span>
        </span>}
        {invaders.slots.map(slot => (
          <span key={slot.label} class="inv-slot">
            <span class="inv-name">{slot.label}</span>
            <span class="inv-cards">
              {slot.cards.length > 0
                ? slot.cards.map((c, i) => <InvaderCardFace key={i} card={c} class="status-invader" />)
                : <span class="status-invader empty" title={`Nothing to ${slot.label.toLowerCase()} this round`} />}
            </span>
          </span>
        ))}
        <span class="inv-slot">
          <span class="inv-name">Deck</span>
          <span class="inv-cards" title={`${invaders.unrevealedCount} invader ${invaders.unrevealedCount === 1 ? 'card' : 'cards'} not yet revealed`}>
            {invaders.unrevealedCount > 0
              ? <InvaderCardBack stage={invaders.nextStage ?? null} class="status-invader" />
              : <span class="status-invader empty" />}
            <span class="status-count">{invaders.unrevealedCount}</span>
          </span>
        </span>
      </span>

      <span class="status-end">{children}</span>

      {open === 'blight' && (
        <CardDialog label="Blight card" onClose={() => setOpen(null)}>
          <div class="notice-card blight">{blight.flipped ? <BlightCard card={blight.flipped} /> : <HealthyBlightCard />}</div>
        </CardDialog>
      )}
      {open === 'adversary' && adversary && (
        <AdversaryDialog name={adversary.name} level={adversary.level} lossCondition={adversary.lossCondition} levels={adversary.levels ?? []} onClose={() => setOpen(null)} />
      )}
    </header>
  );
}

/** A game piece with a number on it. */
function Piece({ src, title, class: cls, children }: { src: string; title: string; class?: string; children: ComponentChildren }) {
  return (
    <span class={cls ? `status-piece ${cls}` : 'status-piece'} title={title}>
      <img src={src} alt="" />
      <span class="status-piece-count" aria-label={title}>{children}</span>
    </span>
  );
}

/** The top card of the invader discard pile, turned on its side as it lies there. */
function Discarded({ card }: { card: InvaderCardView }) {
  return <span class="status-invader sideways"><InvaderCardFace card={card} /></span>;
}

/** A card shown big over the game, closed with the button, Escape or a click outside it. */
function CardDialog({ label, onClose, children }: { label: string; onClose(): void; children: ComponentChildren }) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const el = dialog.current;
    if (el && !el.open) el.showModal();
  }, []);
  return (
    <dialog ref={dialog} class="notice-dialog with-card card-dialog" aria-label={label} onClose={onClose}
      onClick={e => { if (e.target === dialog.current) onClose(); }}>
      {children}
      <div class="notice-actions">
        <button type="button" autofocus onClick={onClose}>Close</button>
      </div>
    </dialog>
  );
}
