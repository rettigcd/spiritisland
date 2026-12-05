import type { ComponentChildren } from 'preact';
import type { GameView } from './api/model';
import { InvaderCard } from './icons';

/** The round, fear, blight and invader cards; whatever else is passed goes at the far right of the same line. */
export function StatusBar({ view, children }: { view: GameView; children?: ComponentChildren }) {
  const { fear, blight, invaders } = view;
  const slot = (name: string, cards: string[]) => (
    <span class="inv-slot"><span class="inv-name">{name}</span> {cards.length > 0 ? cards.map((c, i) => <span key={i}>{i > 0 && ', '}<InvaderCard code={c} /></span>) : '-'}</span>
  );
  return (
    <header class="status">
      <span>Round {view.round}</span>
      <span>{view.phase}</span>
      <span title="Fear in the pool, out of what earns the next fear card">Fear {fear.fearPool}/{fear.fearPoolMax}</span>
      <span title="Fear cards earned and waiting to be revealed in the Invader phase">Earned {fear.earnedCardsPending}</span>
      <span title={fear.terrorLevel < 3 ? `Fear cards still to earn before terror level ${fear.terrorLevel + 1}` : 'Fear cards still to earn for a fear victory'}>
        Terror {fear.terrorLevel > 3 ? 'victory' : <>{fear.terrorLevel} ({fear.cardsToNextTerrorLevel} {fear.cardsToNextTerrorLevel === 1 ? 'card' : 'cards'} to {fear.terrorLevel < 3 ? fear.terrorLevel + 1 : 'victory'})</>}
      </span>
      <span>Blight on card {blight.blightRemainingOnCard}{blight.cardFlipped && blight.card ? ` - ${blight.card}` : ''}</span>
      {slot('Ravage', invaders.ravage)}
      {slot('Build', invaders.build)}
      {/* No Explore slot: that card is flipped and moved to Build within the Invader Phase, so it is first seen as the Build card. */}
      <span class="inv-slot"><span class="inv-name">Deck</span> {invaders.unrevealedCount}</span>
      <span class="status-end">{children}</span>
    </header>
  );
}
