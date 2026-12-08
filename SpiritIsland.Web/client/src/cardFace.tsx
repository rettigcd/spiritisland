import { Fragment, type ComponentChildren } from 'preact';
import { elementImageUrl } from './images';

/**
 * The parts of a power card that the desktop apps draw as pictures (SpiritIsland.Utilities' PowerHeaderDrawer and TokenParser):
 * the range and target in the card's band, and the words in its text that stand for a piece, token, element or terrain.
 * Each picture keeps its word as alternative text, so the card still reads (and copies) as words.
 */

const icon = (name: string) => `/img/icons/icon_${name}.png`;

/** A target filter's picture, by the name the server uses for it (SpiritIsland's Filter). */
const TARGET_ICONS: Record<string, string> = {
  Spirit: icon('spirit'), Jungle: icon('terrain_jungle'), Sands: icon('terrain_sands'), Mountain: icon('terrain_mountain'),
  Wetland: icon('terrain_wetland'), Ocean: icon('terrain_ocean'), Blight: icon('blight'), Dahan: icon('dahan'), Cities: icon('city'),
  Towns: icon('town'), Disease: icon('disease'), Wilds: icon('wilds'), Beast: icon('beast'), Presence: icon('presence'),
  EndlessDark: icon('endless_dark'), Quake: icon('quake'), Invaders: icon('invaders'), Strife: icon('strife'), Incarna: icon('incarna'),
};

const Pic = ({ src, alt, class: cls }: { src: string; alt: string; class?: string }) => <img class={cls} src={src} alt={alt} />;

/** The range as the card shows it: the distance over an arrow, with where it is measured from (a sacred site, or presence in some lands) before it; "-" (no range) as a bar. */
export function CardRange({ range }: { range: string }) {
  if (range === '-') return <Pic class="card-no-range" src={icon('no_range')} alt="no range" />;
  const [distance = '', from] = range.split(':');
  const arrow = <span class="card-range"><b>{distance}</b><img src={icon('range')} alt="" /></span>;
  if (!from) return arrow;
  if (from === 'ss') return <span class="card-from"><Pic src={icon('sacred_site')} alt="sacred site" />{arrow}</span>;
  // from your presence in some lands: those lands, then the presence, then the range
  const lands = from.split(',');
  const black = lands[0] === 'Blight' || lands[0] === 'Dahan'; // a black icon of its own sits beside the presence; a terrain has the presence on it
  return (
    <span class={`card-from${black ? '' : ' on-terrain'}`} title={`from your presence in ${lands.join(' or ')}`}>
      {lands.map(l => TARGET_ICONS[l] ? <Pic key={l} class="card-land" src={TARGET_ICONS[l]} alt={l} /> : <span key={l}>{l}</span>)}
      <Pic class="card-presence" src={icon('presence')} alt="presence" />
      {arrow}
    </span>
  );
}

/** What the card targets, as the desktop apps draw it: a picture where there is one ("No Blight" crossed out), and words for the rest. */
export function CardTarget({ target }: { target: string }) {
  return <span class="card-target">{targetParts(target)}</span>;
}

function targetParts(text: string): ComponentChildren {
  if (text === 'coastal/Wetland') return <><span>Coastal /</span><Pic src={TARGET_ICONS.Wetland!} alt="Wetland" /></>;
  // "2 Dahan" is two of the picture; "Jungle/Wetland" is either, side by side
  const two = /^2 ?(.+)$/.exec(text);
  if (two) return <>{targetParts(two[1]!)}{targetParts(two[1]!)}</>;
  const slash = text.indexOf('/');
  if (slash >= 0) return <>{targetParts(text.slice(0, slash))}<span class="card-target-gap" />{targetParts(text.slice(slash + 1))}</>;

  const not = /^Not? (\w+)$/.exec(text); // "No Blight", "Not Wetland": the picture, crossed out
  const picture = TARGET_ICONS[not ? not[1]! : text];
  if (picture)
    return not
      ? <span class="card-not" title={text}><Pic src={picture} alt={text} /><img src={icon('no_x')} alt="" /></span>
      : <Pic src={picture} alt={text} />;

  switch (text) {
    case 'Blight+Invaders': return <><Pic class="small" src="/img/pieces/piece_blight.png" alt="Blight" /><span class="small">+Invaders</span></>;
    case 'Invaders+Incarna': return <><Pic class="small" src={TARGET_ICONS.Incarna!} alt="Incarna" /><span class="small">+Invaders</span></>;
    case 'Any Spirit': return <><span>Any</span><Pic src={TARGET_ICONS.Spirit!} alt="Spirit" /></>;
    case 'Another Spirit': return <><span>Another</span><Pic src={TARGET_ICONS.Spirit!} alt="Spirit" /></>;
    case 'coastal+Cities': return <><span>Coastal</span><Pic src={TARGET_ICONS.Cities!} alt="Cities" /></>;
  }
  // anything else joined with "+" ("Dahan+Incarna") as its pictures, and plain words as words
  if (text.includes('+'))
    return text.split('+').map((part, i) =>
      <Fragment key={i}>{i > 0 && <span>+</span>}{TARGET_ICONS[part] ? <Pic src={TARGET_ICONS[part]!} alt={part} /> : <span>{part}</span>}</Fragment>);
  return <span>{text}</span>;
}

/** The words in a card's text drawn as pictures, as the desktop apps do (TokenParser), and the picture for each. */
const TEXT_ICONS: Record<string, string> = {
  'sacred site': icon('sacred_site'), destroyedpresence: icon('destroyed_presence'), presence: icon('presence'),
  fast: icon('fast'), slow: icon('slow'), dahan: icon('dahan'), blight: icon('blight'), fear: icon('fear'),
  city: icon('city'), cities: icon('city'), town: icon('town'), towns: icon('town'), explorer: icon('explorer'), explorers: icon('explorer'),
  wetland: icon('terrain_wetland'), jungle: icon('terrain_jungle'), mountain: icon('terrain_mountain'), sands: icon('terrain_sands'),
  beast: icon('beast'), beasts: icon('beast'), disease: icon('disease'), strife: icon('strife'), wilds: icon('wilds'),
  badlands: icon('badlands'), vitality: icon('vitality'), quake: icon('quake'), incarna: icon('incarna'),
  '+1range': icon('plus_one_range'), 'endless-dark': icon('endless_dark'), cardplay: icon('card_play'), impending: icon('card_impending'),
};
const ELEMENT_WORDS = ['sun', 'moon', 'fire', 'air', 'water', 'plant', 'animal', 'earth'];
const TEXT_WORDS = new RegExp(`-or-|\\+1range\\b|\\b(?:${[...Object.keys(TEXT_ICONS).filter(w => w !== '+1range'), ...ELEMENT_WORDS]
  .sort((a, b) => b.length - a.length).join('|')})\\b`, 'gi');

/** A card's text with its keywords as pictures: "1 Fear" is 1 and the fear picture, and "-or-" is "or" between two curls. */
export function CardText({ text }: { text: string }) {
  const parts: ComponentChildren[] = [];
  let last = 0;
  for (const m of text.matchAll(TEXT_WORDS)) {
    if (m.index > last) parts.push(text.slice(last, m.index));
    const word = m[0].toLowerCase();
    parts.push(word === '-or-'
      ? <span class="card-or" key={m.index}><img src={icon('or_curly')} alt="" /> or <img src={icon('or_curly_flipped')} alt="" /></span>
      : ELEMENT_WORDS.includes(word)
        ? <img class="card-element" key={m.index} src={elementImageUrl(word)} alt={m[0]} title={m[0]} />
        : <img class="card-icon" key={m.index} src={TEXT_ICONS[word]} alt={m[0]} title={m[0]} />);
    last = m.index + m[0].length;
  }
  if (last < text.length) parts.push(text.slice(last));
  return <>{parts}</>;
}
