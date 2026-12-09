// Makes the client's pictures in public/img from the repository's one artwork folder (<repo>/artwork), which Vite serves and
// copies into wwwroot. public/img is generated, not committed: `npm run dev`, `npm run typecheck` and `npm run build` run this
// first, so changed or new artwork reaches the client without copying it by hand. A picture is only made again when its artwork is newer.
//
// The folders and names are the artwork's own (img/pieces/piece_city.png is artwork/pieces/piece_city.png), the same names the
// desktop apps use; see src/images.ts. It also writes src/presenceImages.json: the spirits with a presence picture of their own.
//
// The artwork is up to 667 pixels wide, but a token is drawn about 50 pixels wide (twice that on a high-density screen).
// Drawing big pictures that small makes the browser resample every one of them whenever the board repaints, which during a
// drag is every frame and makes the GPU fall behind. So the PNGs are shrunk to at most MAX_SIZE pixels; the page sets the size each is drawn at.
import { copyFileSync, existsSync, mkdirSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { PNG } from 'pngjs';

const here = dirname(fileURLToPath(import.meta.url));
const artwork = join(here, '..', '..', '..', 'artwork');
const target = join(here, '..', 'public', 'img');

const MAX_SIZE = 128;

/** Shrinks a picture so its longer side is at most max, averaging the pixels that each new one covers (weighted by their opacity). */
function shrink(png, max) {
  const scale = max / Math.max(png.width, png.height);
  if (scale >= 1) return png;
  const width = Math.max(1, Math.round(png.width * scale));
  const height = Math.max(1, Math.round(png.height * scale));
  const out = new PNG({ width, height });
  for (let y = 0; y < height; y++) {
    const y0 = Math.floor(y / scale), y1 = Math.max(y0 + 1, Math.min(png.height, Math.ceil((y + 1) / scale)));
    for (let x = 0; x < width; x++) {
      const x0 = Math.floor(x / scale), x1 = Math.max(x0 + 1, Math.min(png.width, Math.ceil((x + 1) / scale)));
      let r = 0, g = 0, b = 0, a = 0, n = 0;
      for (let sy = y0; sy < y1; sy++)
        for (let sx = x0; sx < x1; sx++) {
          const i = (sy * png.width + sx) * 4;
          const alpha = png.data[i + 3];
          r += png.data[i] * alpha; g += png.data[i + 1] * alpha; b += png.data[i + 2] * alpha; a += alpha; n++;
        }
      const o = (y * width + x) * 4;
      out.data[o] = a ? Math.round(r / a) : 0;
      out.data[o + 1] = a ? Math.round(g / a) : 0;
      out.data[o + 2] = a ? Math.round(b / a) : 0;
      out.data[o + 3] = Math.round(a / n);
    }
  }
  return out;
}

let made = 0, current = 0;

/** Makes img/<to> from artwork/<from>, shrunk to at most max pixels (no max: copied as it is). Skipped when already up to date. */
function make(from, to, max) {
  const source = join(artwork, from), dest = join(target, to);
  if (existsSync(dest) && statSync(dest).mtimeMs >= statSync(source).mtimeMs) { current++; return; }
  mkdirSync(dirname(dest), { recursive: true });
  const png = max && from.endsWith('.png') ? PNG.sync.read(readFileSync(source)) : null;
  const small = png ? shrink(png, max) : null;
  if (!png || small === png) copyFileSync(source, dest);
  else writeFileSync(dest, PNG.sync.write(small, { colorType: 6 }));
  made++;
}

// The artwork folders the client draws from, and the largest size each picture is made at (none: copied as it is).
const FOLDERS = {
  pieces: MAX_SIZE, // tokens on the board, the red presence and the coin
  incarna: MAX_SIZE,
  presence_tokens: MAX_SIZE, // each spirit's presence, drawn by SpiritIsland.ArtGen
  elements: MAX_SIZE,
  element_tokens: MAX_SIZE, // the round element tokens down a power card's side
  powers: undefined, // power card pictures, 400 pixels wide; only loaded when a card is shown
  textures: undefined, // texture_power_weave.png: a power card's background
  icons: MAX_SIZE, // speeds, terrains, phases, escalation, destroyed presence
  cards: MAX_SIZE, // deck backs and the cost coins
  badges: MAX_SIZE,
  growth: MAX_SIZE, // a picture for each growth action
  presence_track: 80, // presence track slots, 60x80 (a few are larger)
  terrain: undefined, // the land pictures, repeated across each land
  spirits: undefined, // the spirits' pictures, JPEGs about 600 pixels wide
  flags: undefined, // the adversaries' flags, 234x148
};

for (const [folder, max] of Object.entries(FOLDERS))
  for (const file of readdirSync(join(artwork, folder)))
    if (/\.(png|jpg)$/.test(file)) make(`${folder}/${file}`, `${folder}/${file}`, max);

/**
 * Recolours a picture as the desktop apps' HslColorAdjuster does: every pixel takes the hue and saturation given (0-360, 0-1) and keeps its lightness,
 * scaled toward black (lightness under .5) or white (over .5) as far as the given lightness is from .5.
 */
function colorize(png, hue, saturation, lightness) {
  const l2 = lightness * 2, scale = l2 < 1 ? l2 : l2 > 1 ? 2 - l2 : 1, offset = l2 > 1 ? l2 - 1 : 0;
  const out = new PNG({ width: png.width, height: png.height });
  for (let i = 0; i < png.data.length; i += 4) {
    const r = png.data[i] / 255, g = png.data[i + 1] / 255, b = png.data[i + 2] / 255;
    const l = (Math.max(r, g, b) + Math.min(r, g, b)) / 2 * scale + offset;
    // (HSL.ToRgb)
    const d = saturation * (1 - Math.abs(2 * l - 1)), m = l - d / 2, x = d * (1 - Math.abs((hue / 60) % 2 - 1));
    const [rr, gg, bb] = hue < 60 ? [m + d, m + x, m] : hue < 120 ? [m + x, m + d, m] : hue < 180 ? [m, m + d, m + x]
      : hue < 240 ? [m, m + x, m + d] : hue < 300 ? [m + x, m, m + d] : [m + d, m, m + x];
    out.data[i] = Math.round(rr * 255); out.data[i + 1] = Math.round(gg * 255); out.data[i + 2] = Math.round(bb * 255); out.data[i + 3] = png.data[i + 3];
  }
  return out;
}

/** Makes img/<to> from artwork/<from> by `change` (a PNG to a PNG), when the artwork is newer. For pictures the desktop apps change as they draw them. */
function derive(from, to, change) {
  const source = join(artwork, from), dest = join(target, to);
  if (existsSync(dest) && statSync(dest).mtimeMs >= statSync(source).mtimeMs) { current++; return; }
  mkdirSync(dirname(dest), { recursive: true });
  writeFileSync(dest, PNG.sync.write(change(PNG.sync.read(readFileSync(source))), { colorType: 6 }));
  made++;
}

// A fear card's smoke behind each terror level, in that level's colour (FearCardImageBuilder), and the first level's icon in its colour (it is too light).
const TERROR_COLOURS = [[47, 1, .4], [13, 1, .4], [0, 1, .3]];
TERROR_COLOURS.forEach(([h, s, l], i) => derive('textures/texture_smoke.png', `derived/fear_smoke_${i + 1}.png`, png => colorize(shrink(png, 544), h, s, l)));
derive('icons/icon_terror_level_one.png', 'derived/icon_terror_level_one_tinted.png', png => colorize(shrink(png, MAX_SIZE), ...TERROR_COLOURS[0]));

// The fonts the desktop apps draw with, from where they load them: a card's cost (ResourceImages.UseGameFont) and an invader
// card's letters (UseInvaderFont).
for (const font of ['leaguegothic-regular-webfont.ttf', 'playsir-regular.otf']) {
  const fontSource = join(here, '..', '..', '..', 'SpiritIsland.Utilities', font);
  const fontDest = join(target, 'fonts', font);
  if (existsSync(fontDest) && statSync(fontDest).mtimeMs >= statSync(fontSource).mtimeMs) current++;
  else { mkdirSync(dirname(fontDest), { recursive: true }); copyFileSync(fontSource, fontDest); made++; }
}

// The spirits with a presence picture of their own, by resource name (presence_<name>.png); the others get the red one, turned.
const ownPresence = readdirSync(join(artwork, 'presence_tokens'))
  .filter(f => f.startsWith('presence_') && f.endsWith('.png')).map(f => f.slice('presence_'.length, -'.png'.length));
writeFileSync(join(here, '..', 'src', 'presenceImages.json'), JSON.stringify(ownPresence, null, 2) + '\n');

console.log(`public/img: ${made} made from artwork, ${current} already up to date`);
