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

/** The side a blight card is set up on (BlightCardBuilder.BuildHealthy): what is on its back stays hidden until it flips. */
export function HealthyBlightCard() {
  return (
    <div class="blight-card healthy" role="img" aria-label="Blight card: Healthy Island">
      <div class="blight-card-title">Healthy Island</div>
      <div class="blight-card-body">
        <div class="blight-card-rules">
          <strong><CardText text="2 Blight per player" /></strong>
          <span><CardText text="Any Blight removed from the board returns here." /></span>
          <span><CardText text="If there is ever NO Blight here, flip this card." /></span>
        </div>
      </div>
      <div class="blight-card-edge" />
    </div>
  );
}

/**
 * A Command the Beasts card (CmdBeastBuilder), on its 320x200 layout in units of --u: what it lets the spirits do with the beasts, once, in the
 * Fast phase after it comes into play.
 */
export function CommandBeastsCard({ stage }: { stage: number }) {
  return (
    <div class="beasts-card" role="img" aria-label={`Command the Beasts, stage ${stage === 3 ? 'III' : 'II'}`}>
      <div class="beasts-card-inner" />
      <img class="beasts-card-beast big" src="/img/icons/icon_beast.png" alt="" />
      <div class="beasts-card-title">Command Beasts</div>
      <div class="beasts-card-stage">Stage {stage === 3 ? 'III' : 'II'}</div>
      <div class="beasts-card-use">Use during Fast phase to choose for each <img class="beasts-card-beast" src="/img/icons/icon_beast.png" alt="beast" />:</div>
      <ul class="beasts-card-choices">
        <li><CardText text="1 Damage." /></li>
        <li><CardText text="1 Fear if Invaders are present." /></li>
        <li><CardText text="Push that." /></li>
      </ul>
    </div>
  );
}
