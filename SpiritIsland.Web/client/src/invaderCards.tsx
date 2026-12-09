import { useId } from 'preact/hooks';
import type { InvaderCardView } from './api/model';

/**
 * Invader cards drawn as the desktop apps draw them (SpiritIsland.Utilities' InvaderCardBuilder), on its 200x320 layout: a bisque card with a
 * terrain-filled shape on it, the terrain's letter, the escalation mark on a stage II card that has one, and the stage at the bottom. A card with
 * two terrains is split across the middle. The back is the invader back with the stage on it.
 */

const TERRAIN: Record<string, { picture: string; name: string }> = {
  M: { picture: 'mountains', name: 'Mountain' },
  J: { picture: 'jungle', name: 'Jungle' },
  W: { picture: 'wetlands', name: 'Wetland' },
  S: { picture: 'sand', name: 'Sands' },
  Coastal: { picture: 'ocean', name: 'Coastal lands' },
};
const terrainUrl = (picture: string) => `/img/terrain/terrain_${picture}.jpg`;
const STAGES = ['', 'I', 'II', 'III'];

// The outline of the terrain shape (InvaderCardBuilder's perimeter): the top half, then the bottom half.
const TOP = '20,160 10,90 20,20 100,25 180,20 190,90 180,160';
const BOTTOM = '180,160 190,230 180,290 100,285 20,290 10,230 20,160';

/** What the card's code says: its terrains (one or two) and whether it escalates. Null for a code this does not know. */
function parse(code: string) {
  const m = /^(2)?(M|J|W|S|Coastal)(?:\+(M|J|W|S))?$/.exec(code);
  return m ? { escalation: !!m[1], terrains: [m[2]!, m[3]].filter((t): t is string => !!t) } : null;
}

/** The card's name in words, for its tooltip and for screen readers. */
export function invaderCardName(card: InvaderCardView): string {
  const parsed = parse(card.code);
  const what = parsed ? parsed.terrains.map(t => TERRAIN[t]!.name).join(' + ') : card.code;
  return `${what} (stage ${STAGES[card.stage] ?? card.stage}${parsed?.escalation ? ', escalation' : ''})`;
}

/** The face of an invader card. `class` sizes it (it keeps its shape). */
export function InvaderCardFace({ card, class: cls }: { card: InvaderCardView; class?: string }) {
  const id = useId();
  const parsed = parse(card.code);
  const name = invaderCardName(card);
  const fill = (terrain: string, half: string) => (
    <>
      <pattern id={`${id}-${half}`} patternUnits="userSpaceOnUse" width="200" height="320">
        <image href={terrainUrl(TERRAIN[terrain]!.picture)} width="200" height="320" preserveAspectRatio="xMidYMid slice" />
      </pattern>
    </>
  );
  const letter = (text: string, y: number, size = 60) => (
    <text x="100" y={y} text-anchor="middle" dominant-baseline="central" font-size={size} class="invader-card-letter">{text}</text>
  );
  return (
    <svg class={`invader-card-face${cls ? ` ${cls}` : ''}`} viewBox="0 0 200 320" role="img" aria-label={name}>
      <title>{name}</title>
      <rect width="200" height="320" rx="20" fill="bisque" />
      {!parsed ? (
        letter(card.code, 160, 30)
      ) : parsed.terrains.length === 2 ? (
        <>
          <defs>{fill(parsed.terrains[0]!, 'top')}{fill(parsed.terrains[1]!, 'bottom')}</defs>
          <polygon points={TOP} fill={`url(#${id}-top)`} />
          <polygon points={BOTTOM} fill={`url(#${id}-bottom)`} />
          <polygon points={`${TOP} ${BOTTOM}`} fill="none" stroke="#000" stroke-width="3" stroke-linejoin="round" />
          {letter(parsed.terrains[0]!, 95)}
          {letter(parsed.terrains[1]!, 235)}
        </>
      ) : parsed.terrains[0] === 'Coastal' ? (
        <>
          <defs>{fill('Coastal', 'all')}</defs>
          <polygon points={`${TOP} ${BOTTOM}`} fill={`url(#${id}-all)`} stroke="#000" stroke-width="3" stroke-linejoin="round" />
          {letter('Coastal', 110, 25)}
          {letter('Lands', 245, 25)}
        </>
      ) : (
        <>
          <defs>{fill(parsed.terrains[0]!, 'all')}</defs>
          <polygon points={`${TOP} ${BOTTOM}`} fill={`url(#${id}-all)`} stroke="#000" stroke-width="3" stroke-linejoin="round" />
          {letter(parsed.terrains[0]!, 95)}
          {parsed.escalation && (
            <>
              <ellipse cx="100" cy="225" rx="25" ry="30" fill="bisque" />
              <image href="/img/icons/icon_escalation.png" x="80" y="200" width="40" height="50" />
            </>
          )}
        </>
      )}
      <text x="100" y="303" text-anchor="middle" dominant-baseline="central" font-size="20" class="invader-card-stage">{STAGES[card.stage] ?? ''}</text>
    </svg>
  );
}

/** The back of an invader card: the invader picture with the stage on it (the next card's, on the deck). */
export function InvaderCardBack({ stage, class: cls }: { stage: number | null; class?: string }) {
  const id = useId();
  const name = stage ? `Invader deck: the next card is stage ${STAGES[stage]}` : 'Invader deck';
  return (
    <svg class={`invader-card-face${cls ? ` ${cls}` : ''}`} viewBox="0 0 200 320" role="img" aria-label={name}>
      <title>{name}</title>
      <defs>
        <pattern id={`${id}-back`} patternUnits="userSpaceOnUse" width="200" height="320">
          <image href="/img/cards/card_invader_back.jpg" width="200" height="320" preserveAspectRatio="xMidYMid slice" />
        </pattern>
      </defs>
      <rect width="200" height="320" rx="30" fill="lightsteelblue" />
      <rect x="15" y="15" width="170" height="290" rx="20" fill={`url(#${id}-back)`} />
      {stage && <text x="100" y="160" text-anchor="middle" dominant-baseline="central" font-size="100" class="invader-card-back-stage">{stage}</text>}
    </svg>
  );
}
