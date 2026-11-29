import presenceSpirits from './presenceImages.json';
// Which picture to draw for a token. The server sends the engine's own image name (TokenView.image); these are the pictures
// copied into public/img (see scripts/copy-images.mjs). A token with no picture here is drawn as a labelled circle instead.

const files: Record<string, string> = {
  City: 'tokens/city.png',
  Town: 'tokens/town.png',
  Explorer: 'tokens/explorer.png',
  Dahan: 'tokens/dahan.png',
  Dahan_Solid: 'tokens/dahan.png', // Dahan made unchangeable by Stubborn Solidity
  Blight: 'tokens/blight.png',
  Beast: 'tokens/beast.png',
  Wilds: 'tokens/wilds.png',
  Disease: 'tokens/disease.png',
  Strife: 'tokens/strife.png',
  Badlands: 'tokens/badlands.png',
  Vitality: 'tokens/vitality.png',
  Quake: 'tokens/quake.png',
  Defend: 'tokens/defend1orange.png',
  Isolate: 'tokens/isolateorange.png',
};

// Incarna pictures are named by spirit, with a "+" for the empowered side. The engine's names are "<Spirit>_Incarna" and
// "<Spirit>_Incarna_Empowered"; Thunderspeaker's picture is called "T" rather than "Ts".
const incarnaFile: Record<string, string> = { Ts: 'T' };
const incarna = /^(.+)_Incarna(_Empowered)?$/;

export const STRIFE_IMAGE = '/img/tokens/strife.png';
export const PRESENCE_IMAGE = '/img/presence/red.png';

/**
 * The picture for a presence track slot, named from the slot's code the way the desktop app does (SpiritIsland's ToResourceName):
 * lowercase, quotes dropped, anything but letters and digits an underscore, trailing underscores dropped, starting and ending in a letter.
 */
export function trackImageUrl(code: string): string {
  return `/img/tracks/${resourceName(code)}.png`;
}

/** The spirit's round badge (public/img/badges, named from the spirit's name the same way). */
export const badgeUrl = (spiritName: string) => `/img/badges/${resourceName(spiritName)}.png`;

/** The name the MAUI app gives a picture of something called <code>: lowercase, quotes dropped, anything but letters and digits an underscore. */
function resourceName(code: string): string {
  let name = '';
  for (const ch of code) {
    if (ch === "'") continue;
    name += /[a-z0-9]/i.test(ch) ? ch.toLowerCase() : '_';
  }
  while (name.length > 1 && name.endsWith('_')) name = name.slice(0, -1);
  if (!/^[a-z]/.test(name)) name = 'z' + name;
  if (!/[a-z]$/.test(name)) name += 'z';
  return name;
}

export const isPresence = (image: string) => image.startsWith('Presence:');

/**
 * The spirits that have a presence picture of their own, drawn like the desktop apps do (the spirit's artwork laid over the
 * presence shape; see SpiritIsland.Web.PresenceImages, which writes the pictures and this list). The others get the red one, turned.
 */
const ownPresence = new Set<string>(presenceSpirits);

/** The spirit's own presence picture, or null if it has none. */
export function presenceImageUrl(image: string): string | null {
  const spirit = image.slice('Presence:'.length);
  return ownPresence.has(spirit) ? `/img/presence/${spirit.replace(/ /g, '_')}.png` : null;
}

/** The picture for a token, or null when there is none (draw a circle). A spirit's presence is not here: see {@link presenceHue}. */
export function tokenImageUrl(image: string): string | null {
  const file = files[image];
  if (file) return `/img/${file}`;
  const match = incarna.exec(image);
  if (match) return `/img/incarna/${incarnaFile[match[1]!] ?? match[1]}${match[2] ? '+' : ''}.png`;
  return null;
}

/**
 * Presence is one red picture for every spirit, turned to a colour of its own so the spirits can be told apart. The hue is
 * worked out from the spirit's name, so a spirit has the same colour everywhere and in every game.
 */
export function presenceHue(image: string): number {
  const name = image.slice('Presence:'.length);
  const spread = spreadHues.get(name);
  if (spread !== undefined) return spread;
  let h = 0;
  for (const ch of name) h = (h * 31 + ch.charCodeAt(0)) >>> 0;
  return h % 360;
}

const spreadHues = new Map<string, number>();

/**
 * At a table with several spirits the colours come from the order of the seats, spread round the colour wheel, so no two spirits at the table can
 * look alike (colours worked out from names alone can be close). Solo games keep the colour from the name.
 */
export function spreadPresenceHues(spiritNames: readonly string[]) {
  spreadHues.clear();
  if (spiritNames.length < 2) return;
  spiritNames.forEach((name, i) => spreadHues.set(name, Math.round((15 + (i * 360) / spiritNames.length) % 360)));
}
