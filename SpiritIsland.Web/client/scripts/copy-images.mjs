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
  presence_track: 80, // presence track slots, 60x80 (a few are larger)
  terrain: undefined, // the land pictures, repeated across each land
  spirits: undefined, // the spirits' pictures, JPEGs about 600 pixels wide
};

for (const [folder, max] of Object.entries(FOLDERS))
  for (const file of readdirSync(join(artwork, folder)))
    if (/\.(png|jpg)$/.test(file)) make(`${folder}/${file}`, `${folder}/${file}`, max);

// The font the desktop apps draw a card's cost in (ResourceImages.UseGameFont), from where they load it.
const fontSource = join(here, '..', '..', '..', 'SpiritIsland.Utilities', 'leaguegothic-regular-webfont.ttf');
const fontDest = join(target, 'fonts', 'leaguegothic-regular-webfont.ttf');
if (existsSync(fontDest) && statSync(fontDest).mtimeMs >= statSync(fontSource).mtimeMs) current++;
else { mkdirSync(dirname(fontDest), { recursive: true }); copyFileSync(fontSource, fontDest); made++; }

// The spirits with a presence picture of their own, by resource name (presence_<name>.png); the others get the red one, turned.
const ownPresence = readdirSync(join(artwork, 'presence_tokens'))
  .filter(f => f.startsWith('presence_') && f.endsWith('.png')).map(f => f.slice('presence_'.length, -'.png'.length));
writeFileSync(join(here, '..', 'src', 'presenceImages.json'), JSON.stringify(ownPresence, null, 2) + '\n');

console.log(`public/img: ${made} made from artwork, ${current} already up to date`);
