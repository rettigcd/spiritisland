import presenceSpirits from './presenceImages.json';
// The pictures are the repository's artwork, with the artwork's own folders and names: /img/pieces/piece_city.png is
// <repo>/artwork/pieces/piece_city.png, made into public/img by scripts/copy-images.mjs.

// Which picture to draw for a token. The server sends the engine's own image name (TokenView.image). A token with no picture
// here is drawn as a labelled circle instead.
const files: Record<string, string> = {
  City: 'pieces/piece_city.png',
  Town: 'pieces/piece_town.png',
  Explorer: 'pieces/piece_explorer.png',
  Dahan: 'pieces/piece_dahan.png',
  Dahan_Solid: 'pieces/piece_dahan_solid.png', // Dahan made unchangeable by Stubborn Solidity
  Blight: 'pieces/piece_blight.png',
  Beast: 'pieces/piece_beast.png',
  Wilds: 'pieces/piece_wilds.png',
  Disease: 'pieces/piece_disease.png',
  Strife: 'pieces/piece_strife.png',
  Badlands: 'pieces/piece_badlands.png',
  Vitality: 'pieces/piece_vitality.png',
  Quake: 'pieces/piece_quake.png',
  Defend: 'pieces/piece_defend.png',
  Isolate: 'pieces/piece_isolate.png',
};

// Incarna pictures are named by spirit in lowercase (incarna_eeb.png, incarna_eeb_empowered.png). The engine's names are
// "<Spirit>_Incarna" and "<Spirit>_Incarna_Empowered"; Thunderspeaker's picture is called "t" rather than "ts".
const incarnaFile: Record<string, string> = { Ts: 'T' };
const incarna = /^(.+)_Incarna(_Empowered)?$/;

export const STRIFE_IMAGE = '/img/pieces/piece_strife.png';
export const PRESENCE_IMAGE = '/img/pieces/piece_presence.png';

/** An element's picture: "Sun" or "sun" is /img/elements/element_sun.png. */
export const elementImageUrl = (element: string) => `/img/elements/element_${element.toLowerCase()}.png`;

/**
 * The picture for a presence track slot, named from the slot's code the way the desktop app does (SpiritIsland's ToResourceName):
 * lowercase, quotes dropped, anything but letters and digits an underscore, trailing underscores dropped, starting and ending in a letter.
 */
export function trackImageUrl(code: string): string {
  return `/img/presence_track/track_${resourceName(code)}.png`;
}

/** The spirit's round badge, named from the spirit's name the same way. */
export const badgeUrl = (spiritName: string) => `/img/badges/bdg_${resourceName(spiritName)}.png`;

/**
 * The name the artwork gives a picture of something called <code> (SpiritIsland's ToResourceName): lowercase, quotes dropped,
 * anything but letters and digits an underscore.
 */
export function resourceName(code: string): string {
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
 * The spirits that have a presence picture of their own, by resource name: the spirit's artwork laid over the presence shape,
 * drawn by SpiritIsland.ArtGen into <repo>/artwork/presence_tokens. scripts/copy-images.mjs writes the pictures and this list.
 * The others get the red one, turned.
 */
const ownPresence = new Set<string>(presenceSpirits);

/** The spirit's own presence picture, or null if it has none. */
export function presenceImageUrl(image: string): string | null {
  const name = resourceName(image.slice('Presence:'.length));
  return ownPresence.has(name) ? `/img/presence_tokens/presence_${name}.png` : null;
}

/** The picture for a token, or null when there is none (draw a circle). A spirit's presence is not here: see {@link presenceHue}. */
export function tokenImageUrl(image: string): string | null {
  const file = files[image];
  if (file) return `/img/${file}`;
  const match = incarna.exec(image);
  if (match) return `/img/incarna/incarna_${(incarnaFile[match[1]!] ?? match[1]!).toLowerCase()}${match[2] ? '_empowered' : ''}.png`;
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
