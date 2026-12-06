// In a solo game, in a real Chrome: the Minor and Major decks are always on the table with the island and can be moved about it; when the game asks
// which deck to draw from they stay where they are, are ringed, and can be clicked, or dragged onto the spirit's panel (dropped elsewhere they are
// not chosen). Run against a server like table-smoke.mjs
// (SMOKE_URL, SMOKE_SHOTS, CHROME as there).
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';

const URL = process.env.SMOKE_URL ?? 'http://localhost:5080/';
const SHOTS = process.env.SMOKE_SHOTS ?? null;
const CHROME = process.env.CHROME ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const ACCESS_TOKEN = process.env.SMOKE_ACCESS_TOKEN ?? 'blue32';
if (SHOTS) mkdirSync(SHOTS, { recursive: true });

const sleep = ms => new Promise(r => setTimeout(r, ms));
const browser = await puppeteer.launch({ executablePath: CHROME, headless: true, args: ['--no-sandbox'], defaultViewport: { width: 1400, height: 900 } });
const centre = box => ({ x: box.x + box.width / 2, y: box.y + box.height / 2 });
let failure = null;
let deckAt; // where the first deck was left, when the game was not asking

/** Starts a solo game of River and picks "Gain Power Card" in its Growth, so the game asks which deck to draw from. */
async function reachTheChoice() {
  const page = await (await browser.createBrowserContext()).newPage();
  await page.evaluateOnNewDocument(token => localStorage.setItem('accessToken', token), ACCESS_TOKEN);
  await page.goto(URL, { waitUntil: 'domcontentloaded' });
  await page.waitForFunction(() => [...document.querySelectorAll('form option')].some(o => o.value.startsWith('River')), { timeout: 40000 });
  await page.select('form select', 'River Surges in Sunlight');
  await sleep(300);
  await page.click('form button[type=submit]');
  await page.waitForSelector('.decision ul.options button', { timeout: 20000 });
  await sleep(800);

  // the decks are there from the start, and not yet something to choose
  const early = await page.evaluate(() => ({ decks: document.querySelectorAll('.island-wrap .deck').length, inSpiritPanel: document.querySelectorAll('.spirit .deck').length, selectable: document.querySelectorAll('.deck.selectable').length }));
  if (early.decks !== 2 || early.inSpiritPanel !== 0 || early.selectable !== 0) throw new Error(`the decks are not on the table with the island: ${JSON.stringify(early)}`);

  // until a choice is open a deck can be picked up and put down elsewhere
  const was = await (await page.$('.deck')).boundingBox();
  const grab = centre(was);
  await page.mouse.move(grab.x, grab.y);
  await page.mouse.down();
  await page.mouse.move(grab.x + 150, grab.y - 80, { steps: 8 });
  await page.mouse.up();
  await sleep(200);
  deckAt = await (await page.$('.deck')).boundingBox();
  if (Math.abs(deckAt.x - was.x - 150) > 3 || Math.abs(deckAt.y - was.y + 80) > 3) throw new Error(`the deck did not move where it was dragged: ${was.x},${was.y} -> ${deckAt.x},${deckAt.y}`);
  const island = await (await page.$('.island-wrap')).boundingBox();
  if (deckAt.x < island.x || deckAt.y < island.y || deckAt.x + deckAt.width > island.x + island.width || deckAt.y + deckAt.height > island.y + island.height) throw new Error('the deck was put outside the island box');

  const asked = await page.evaluate(() => { const b = [...document.querySelectorAll('.decision ul.options button')].find(x => /gain power card/i.test(x.textContent) && !x.disabled); b?.click(); return !!b; });
  if (!asked) throw new Error('no "Gain Power Card" in the Growth');
  await page.waitForFunction(() => document.querySelectorAll('.deck.selectable').length === 2, { timeout: 8000 });
  return page;
}

try {
  const page = await reachTheChoice();
  await page.mouse.move(5, 5); // (the ring turns solid under the pointer)
  await sleep(150);
  const ring = await page.evaluate(() => getComputedStyle(document.querySelector('.deck.selectable')).outlineStyle);
  const moved = await (await page.$('.deck.selectable')).boundingBox();
  if (Math.abs(moved.x - deckAt.x) > 1 || Math.abs(moved.y - deckAt.y) > 1) throw new Error('the deck is not where it was left when the choice came');
  if (ring !== 'dashed') throw new Error(`the decks that can be chosen are not ringed: ${ring}`);
  if (SHOTS) await page.screenshot({ path: `${SHOTS}/decks.png` });

  // dropped on the island, away from the spirit: not chosen
  const minor = centre(await (await page.$('.deck.selectable')).boundingBox());
  await page.mouse.move(minor.x, minor.y);
  await page.mouse.down();
  await page.mouse.move(minor.x - 20, minor.y + 10, { steps: 3 });
  await page.mouse.move(300, 300, { steps: 10 });
  await page.mouse.up();
  await sleep(500);
  if (await page.evaluate(() => document.querySelectorAll('.deck.selectable').length) !== 2) throw new Error('a deck dropped away from the spirit was chosen');
  const stayed = await (await page.$('.deck.selectable')).boundingBox();
  if (Math.abs(stayed.x - deckAt.x) > 1 || Math.abs(stayed.y - deckAt.y) > 1) throw new Error('a deck that can be chosen was moved by dragging it')

  // dropped on the spirit's panel but not on a card area (on its growth, say): not chosen
  const panel = await (await page.$('.side .spirit')).boundingBox();
  const growth = { x: panel.x + 40, y: panel.y + 60 };
  if (await page.evaluate(p => document.elementFromPoint(p.x, p.y)?.closest('[data-drop-zone]') !== null, growth)) throw new Error('the test aimed at a card area, not at the rest of the panel');
  await page.mouse.move(minor.x, minor.y);
  await page.mouse.down();
  await page.mouse.move(minor.x - 20, minor.y + 10, { steps: 3 });
  await page.mouse.move(growth.x, growth.y, { steps: 10 });
  await sleep(150);
  if (await page.evaluate(() => document.querySelector('.zone.deck-over') !== null)) throw new Error('a place that is not a card area showed it could take the deck');
  await page.mouse.up();
  await sleep(500);
  if (await page.evaluate(() => document.querySelectorAll('.deck.selectable').length) !== 2) throw new Error('a deck dropped on the panel, away from the card areas, was chosen');

  // dropped on a card area (here the Discard area, not the Hand): chosen
  const target = centre(await (await page.$('.side [data-drop-zone="discard"]')).boundingBox());
  await page.mouse.move(minor.x, minor.y);
  await page.mouse.down();
  await page.mouse.move(minor.x - 20, minor.y + 10, { steps: 3 });
  await page.mouse.move(target.x, target.y, { steps: 10 });
  await sleep(150);
  const marked = await page.evaluate(() => document.querySelector('.zone.deck-over') !== null);
  await page.mouse.up();
  await page.waitForFunction(() => document.querySelectorAll('.deck.selectable').length === 0, { timeout: 5000 });
  if (!marked) throw new Error('the card area did not show it could take the deck');
  await page.close();

  // ---- a click chooses too
  const second = await reachTheChoice();
  await second.click('.deck.selectable:last-of-type');
  await second.waitForFunction(() => document.querySelectorAll('.deck.selectable').length === 0, { timeout: 5000 });
}
catch (e) {
  failure = e.message;
}
await browser.close();
if (failure) { console.log(`DECKS TEST FAILED: ${failure}`); process.exit(1); }
console.log('Decks test passed');
