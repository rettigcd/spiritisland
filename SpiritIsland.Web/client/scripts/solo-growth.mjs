// In a solo game, in a real Chrome: the growth part of the spirit panel (the growth actions and the two presence tracks) is open for the Growth phase,
// folds away by itself when the game moves on, and can be opened or folded by clicking its title at any time. Run against a server like
// table-smoke.mjs (SMOKE_URL, SMOKE_SHOTS, CHROME as there).
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';

const URL = process.env.SMOKE_URL ?? 'http://localhost:5080/';
const SHOTS = process.env.SMOKE_SHOTS ?? null;
const CHROME = process.env.CHROME ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const ACCESS_TOKEN = process.env.SMOKE_ACCESS_TOKEN ?? 'blue32';
if (SHOTS) mkdirSync(SHOTS, { recursive: true });

const sleep = ms => new Promise(r => setTimeout(r, ms));
const browser = await puppeteer.launch({ executablePath: CHROME, headless: true, args: ['--no-sandbox'], defaultViewport: { width: 1400, height: 900 } });
let failure = null;

const state = page => page.evaluate(() => ({
  open: document.querySelector('.fold-button')?.getAttribute('aria-expanded') === 'true',
  title: document.querySelector('.fold-button')?.textContent.trim() ?? '',
  growth: document.querySelectorAll('.side ul.growth').length,
  tracks: document.querySelectorAll('.side .track-row').length,
  chevron: document.querySelector('.fold-button .chevron')?.classList.contains('open') ?? null,
  phase: document.querySelector('.status span:nth-child(2)')?.textContent.trim() ?? '',
}));

try {
  const page = await (await browser.createBrowserContext()).newPage();
  await page.evaluateOnNewDocument(token => localStorage.setItem('accessToken', token), ACCESS_TOKEN);
  await page.goto(URL, { waitUntil: 'domcontentloaded' });
  await page.waitForFunction(() => [...document.querySelectorAll('form option')].some(o => o.value.startsWith('River')), { timeout: 40000 });
  await page.select('form select', 'River Surges in Sunlight');
  await sleep(300);
  await page.click('form button[type=submit]');
  await page.waitForSelector('.decision ul.options button', { timeout: 20000 });
  await sleep(800);

  // open for the Growth phase
  let s = await state(page);
  if (!(s.open && s.growth === 1 && s.tracks === 2 && s.chevron === true && /^Growth \(pick \d\)$/.test(s.title.replace('›', '').trim()))) throw new Error(`the growth part is not open in the Growth phase: ${JSON.stringify(s)}`);

  // the phase bar is there in a solo game too, with the player's line in the current phase; the menu has no board choices and no sound
  const bar = await page.evaluate(() => ({ phases: document.querySelectorAll('.phase-bar .phase').length, current: document.querySelector('.phase-bar .phase.current')?.getAttribute('aria-label'), you: document.querySelectorAll('.phase-line.you').length }));
  if (bar.phases !== 5 || bar.current !== 'Growth' || bar.you !== 1) throw new Error(`the solo phase bar is wrong: ${JSON.stringify(bar)}`);
  await page.click('.menu-button');
  const menu = await page.evaluate(() => [...document.querySelectorAll('.menu-list li')].map(li => li.getAttribute('role') === 'separator' ? '-' : li.textContent.trim()));
  if (menu.some(t => /^Show |Sound/.test(t))) throw new Error(`the menu still has: ${menu.join(' | ')}`);
  await page.click('.menu-button');

  // the title folds and opens it (here, with no choice that needs it open)
  const needsIt = await page.evaluate(() => document.querySelector('.fold-button').disabled);
  if (!needsIt) {
    await page.click('.fold-button');
    s = await state(page);
    if (s.open || s.growth !== 0 || s.tracks !== 0 || s.chevron !== false || !/^Growth$/.test(s.title.replace('›', '').trim())) throw new Error(`clicking the title did not fold it: ${JSON.stringify(s)}`);
    await page.click('.fold-button');
    s = await state(page);
    if (!s.open || s.growth !== 1 || s.tracks !== 2) throw new Error(`clicking the title again did not open it: ${JSON.stringify(s)}`);
  }

  // play on until the game moves out of Growth: the part folds by itself
  for (let i = 0; i < 60 && (await state(page)).phase === 'Growth'; ++i) {
    await page.evaluate(() => {
      const buttons = [...document.querySelectorAll('.decision ul.options button')].filter(b => !b.disabled);
      (buttons.find(b => !/^(done|undo)/i.test(b.textContent.trim())) ?? buttons[0])?.click();
    });
    await sleep(500);
  }
  s = await state(page);
  if (s.phase === 'Growth') throw new Error('the game never left the Growth phase');
  console.log(`phase now ${s.phase}`);
  if (s.open || s.growth !== 0 || s.tracks !== 0) throw new Error(`the growth part did not fold when the game moved on: ${JSON.stringify(s)}`);
  if (SHOTS) await page.screenshot({ path: `${SHOTS}/growth-folded.png` });

  // it can be opened and folded again by hand
  await page.click('.fold-button');
  s = await state(page);
  if (!s.open || s.growth !== 1 || s.tracks !== 2) throw new Error(`the title did not open it after the phase: ${JSON.stringify(s)}`);
  await page.click('.fold-button');
  if ((await state(page)).open) throw new Error('the title did not fold it again');
}
catch (e) {
  failure = e.message;
}
await browser.close();
if (failure) { console.log(`GROWTH TEST FAILED: ${failure}`); process.exit(1); }
console.log('Growth test passed');
