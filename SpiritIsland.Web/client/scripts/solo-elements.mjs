// In a solo game, in a real Chrome: a choice of an element (Lure of the Deep Wilderness's growth) shows a small window that does not block the game,
// with the elements on offer in the game's order, that can be moved by its title; an element is chosen by clicking it, or by dragging it onto the
// spirit's badge. Run against a server like table-smoke.mjs (SMOKE_URL, SMOKE_SHOTS, CHROME as there).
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

/** Starts a solo game of Lure and plays until it asks for an element. */
async function reachTheChoice() {
  const page = await (await browser.createBrowserContext()).newPage(); // (a fresh browser each time)
  await page.evaluateOnNewDocument(token => localStorage.setItem('accessToken', token), ACCESS_TOKEN);
  await page.goto(URL, { waitUntil: 'domcontentloaded' });
  await page.waitForFunction(() => [...document.querySelectorAll('form option')].some(o => o.value.startsWith('Lure')), { timeout: 40000 });
  await page.select('form select', 'Lure of the Deep Wilderness');
  await sleep(300);
  await page.click('form button[type=submit]');
  await page.waitForSelector('.decision ul.options button', { timeout: 20000 });
  for (let i = 0; i < 60; ++i) {
    if (await page.$('.element-popup')) return page;
    await sleep(500);
    // the growth with the element (or whatever the first choice is)
    await page.evaluate(() => {
      const buttons = [...document.querySelectorAll('.decision ul.options button')].filter(b => !b.disabled);
      const pick = buttons.find(b => /moon|element/i.test(b.textContent)) ?? buttons.find(b => !/^(done|undo)/i.test(b.textContent.trim())) ?? buttons[0];
      pick?.click();
    });
    await sleep(700);
  }
  throw new Error(`never reached a choice of an element (the page says: ${(await page.evaluate(() => document.body.innerText)).slice(0, 200).split(String.fromCharCode(10)).join(' | ')})`);
}

try {
  // ---- drag an element onto the spirit's badge
  const page = await reachTheChoice();
  const names = await page.evaluate(() => [...document.querySelectorAll('.element-chip')].map(b => b.getAttribute('aria-label')));
  console.log(`elements offered: ${names.join(', ')}`);
  const ORDER = ['Sun', 'Moon', 'Fire', 'Air', 'Water', 'Earth', 'Plant', 'Animal', 'Any'];
  if (names.length < 2 || names.some((n, i) => i > 0 && ORDER.indexOf(n) < ORDER.indexOf(names[i - 1]))) throw new Error(`the elements are not in the game's order: ${names.join(', ')}`);

  const style = await page.evaluate(() => { const p = document.querySelector('.element-popup'); return { background: getComputedStyle(p).backgroundColor, inDialog: p.closest('dialog') !== null }; });
  if (style.inDialog) throw new Error('the popup is in a modal dialog');
  if (!/0\.7|0\.69|0\.70/.test(style.background) && !/\/ ?0\.7/.test(style.background)) throw new Error(`the popup background is not 30% transparent: ${style.background}`);
  if (SHOTS) await page.screenshot({ path: `${SHOTS}/elements.png` });

  // it does not block the game: the choices below can still be pressed (checked, not pressed)
  if (await page.evaluate(() => document.querySelectorAll('.decision ul.options button:not([disabled])').length) === 0) throw new Error('the choices below are not available');

  // moved by its title
  const before = await (await page.$('.element-popup')).boundingBox();
  const title = centre(await (await page.$('.element-popup-title')).boundingBox());
  await page.mouse.move(title.x, title.y);
  await page.mouse.down();
  await page.mouse.move(title.x + 120, title.y + 70, { steps: 6 });
  await page.mouse.up();
  await sleep(200);
  const after = await (await page.$('.element-popup')).boundingBox();
  if (Math.abs(after.x - before.x - 120) > 3 || Math.abs(after.y - before.y - 70) > 3) throw new Error(`the title did not move the window: ${before.x},${before.y} -> ${after.x},${after.y}`);

  // dragged onto the badge: chosen
  const chip = centre(await (await page.$('.element-chip')).boundingBox());
  const badge = centre(await (await page.$('.side .spirit-badge:not(.other)')).boundingBox());
  await page.mouse.move(chip.x, chip.y);
  await page.mouse.down();
  await page.mouse.move(chip.x + 15, chip.y + 15, { steps: 3 });
  await page.mouse.move(badge.x, badge.y, { steps: 10 });
  await sleep(150);
  const marked = await page.evaluate(() => document.querySelector('.side .spirit-badge.drop-over') !== null);
  await page.mouse.up();
  await page.waitForFunction(() => !document.querySelector('.element-popup'), { timeout: 5000 });
  if (!marked) throw new Error('the badge did not show it could take the element');
  await page.close();

  // ---- dropped anywhere else it is not chosen; a click chooses
  const second = await reachTheChoice();
  const chipBox = centre(await (await second.$('.element-chip')).boundingBox());
  await second.mouse.move(chipBox.x, chipBox.y);
  await second.mouse.down();
  await second.mouse.move(chipBox.x - 40, chipBox.y + 300, { steps: 8 });
  await second.mouse.up();
  await sleep(500);
  if (!(await second.$('.element-popup'))) throw new Error('an element dropped away from the badge was chosen');
  await second.click('.element-chip');
  await second.waitForFunction(() => !document.querySelector('.element-popup'), { timeout: 5000 });
}
catch (e) {
  failure = e.message;
}
await browser.close();
if (failure) { console.log(`ELEMENTS TEST FAILED: ${failure}`); process.exit(1); }
console.log('Elements test passed');
