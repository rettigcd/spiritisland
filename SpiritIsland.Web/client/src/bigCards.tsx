import type { BlightCardView, FearCardView } from './api/model';
import { CardText } from './cardFace';

/**
 * The fear and blight cards, drawn as the desktop apps draw them (SpiritIsland.Utilities' FearCardImageBuilder and BlightCardBuilder), on the same
 * layout, scaled to the width they are shown at (in units of --u: 1/300 of a fear card's width, 1/448 of a blight card's). Their keywords are icons,
 * as on a power card.
 */

const TERROR_ICONS = ['/img/derived/icon_terror_level_one_tinted.png', '/img/icons/icon_terror_level_two.png', '/img/icons/icon_terror_level_three.png'];

/**
 * A fear card: its name, then what it does at each terror level under that level's smoke and icon. When it is resolved at one level
 * (`activeLevel`), the other levels are faded.
 */
export function FearCard({ card }: { card: FearCardView }) {
  const active = card.activeLevel ?? null;
  return (
    <div class="fear-card" role="img" aria-label={`Fear card: ${card.name}`}>
      <div class="fear-card-inner" />
      <div class="fear-card-title">{card.name}</div>
      {card.levels.map((text, i) => (
        <div key={i} class={`fear-card-level${active !== null && active !== i + 1 ? ' faded' : ''}${active === i + 1 ? ' active' : ''}`} style={{ '--level': i }}>
          <div class="fear-card-smoke">
            <img src={`/img/derived/fear_smoke_${i + 1}.png`} alt="" />
            <img class="fear-card-terror" src={TERROR_ICONS[i]} alt={`Terror level ${i + 1}`} title={`Terror level ${i + 1}`} />
          </div>
          <p><CardText text={text} /></p>
        </div>
      ))}
    </div>
  );
}

/** The flipped side of a blight card: "Blighted Island" (or "Still Healthy"), the card's name and what it does, and the blight it puts on itself. */
export function BlightCard({ card }: { card: BlightCardView }) {
  return (
    <div class={`blight-card${card.stillHealthy ? ' still-healthy' : ''}`} role="img" aria-label={`Blight card: ${card.name}`}>
      <div class="blight-card-title">{card.stillHealthy ? 'Still Healthy' : 'Blighted Island'}</div>
      <div class="blight-card-body">
        <div class="blight-card-what">
          <strong><CardText text={card.name} /></strong>
          <span><CardText text={card.description} /></span>
        </div>
        <div class="blight-card-rules">
          <strong><CardText text={`${card.blightPerPlayer} Blight per player.`} /></strong>
          <span><CardText text="Any Blight removed from the board returns here." /></span>
          <span><CardText text="If there is ever NO Blight here," />{' '}
            {card.stillHealthy
              ? <><CardText text="draw a new Blight Card." /> <strong>It comes into play already flipped.</strong></>
              : 'players lose.'}
          </span>
        </div>
      </div>
      <div class="blight-card-edge" />
    </div>
  );
}
