// Two tabs of ONE browser playing two seats of the same table (one person playing two spirits): the tabs share localStorage, so this checks that each
// tab plays its own seat, keeps it after a refresh, and can switch to the browser's other seat. Run against a server like table-smoke.mjs
// (SMOKE_URL, SMOKE_SHOTS, CHROME as there). Exit code 1 when a tab plays the wrong seat.
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';

const URL = process.env.SMOKE_URL ?? 'http://localhost:5080/';
const SHOTS = process.env.SMOKE_SHOTS ?? null;
const CHROME = process.env.CHROME ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const ACCESS_TOKEN = process.env.SMOKE_ACCESS_TOKEN ?? 'blue32';
if (SHOTS) mkdirSync(SHOTS, { recursive: true });

const browser = await puppeteer.launch({ executablePath: CHROME, headless: true, args: ['--no-sandbox'], defaultViewport: { width: 1400, height: 900 } });
const problems = [];
const text = page => page.evaluate(() => document.body.innerText);
const shot = (page, file) => SHOTS ? page.screenshot({ path: `${SHOTS}/${file}.png` }) : Promise.resolve();
async function waitFor(page, what, fn, timeout = 15000) {
  try { await page.waitForFunction(fn, { timeout, polling: 250 }); } // (timed: a background tab runs no animation frames)
  catch { throw new Error(`timed out waiting for ${what}; the page says: ${(await text(page)).slice(0, 300).split(String.fromCharCode(10)).join(' | ')}`); }
}
async function typeInto(page, label, value) {
  const input = await page.evaluateHandle(l => [...document.querySelectorAll('label')].find(x => x.textContent.trim().startsWith(l))?.querySelector('input'), label);
  await input.asElement().click({ clickCount: 3 });
  await input.asElement().type(value);
}
async function clickButton(page, label) {
  const ok = await page.evaluate(l => { const b = [...document.querySelectorAll('button')].find(x => x.textContent.trim().startsWith(l) && !x.disabled); b?.click(); return !!b; }, label);
  if (!ok) throw new Error(`no enabled button "${label}" on: ${(await text(page)).slice(0, 300)}`);
}
async function setSelect(page, label, value) {
  await page.evaluate((l, v) => {
    const s = [...document.querySelectorAll('label')].find(x => x.textContent.trim().startsWith(l))?.querySelector('select');
    if (s) { s.value = v; s.dispatchEvent(new Event('change', { bubbles: true })); }
  }, label, value);
}

let failure = null;
try {
  await fetch(`${URL}api/options`, { headers: { 'X-Access-Token': ACCESS_TOKEN } }).catch(() => undefined);
  const context = await browser.createBrowserContext(); // ONE browser: both tabs share its localStorage
  const tab = async name => {
    const page = await context.newPage();
    await page.evaluateOnNewDocument(token => localStorage.setItem('accessToken', token), ACCESS_TOKEN);
    page.on('pageerror', e => problems.push(`${name} page error: ${e.message}`));
    page.on('console', m => { if (m.type() === 'error') problems.push(`${name} console: ${m.text()}`); });
    return page;
  };

  const one = await tab('tab 1');
  await one.goto(URL, { waitUntil: 'domcontentloaded' });
  await one.waitForSelector('form');
  await clickButton(one, 'Multi-player');
  await one.waitForFunction(() => document.body.innerText.includes('Play with others'), { polling: 250 });
  await typeInto(one, 'Your name', 'Ann');
  await clickButton(one, 'Make a table');
  await one.waitForFunction(() => location.hash.startsWith('#/table/'));
  const id = (await one.evaluate(() => location.hash)).replace('#/table/', '');

  // a second tab of the same browser opens the table: it is not Ann; it offers Ann's seat or a free one
  const two = await tab('tab 2');
  await two.goto(`${URL}#/table/${id}`, { waitUntil: 'domcontentloaded' });
  await waitFor(two, 'tab 2 to offer the seat or a free one', () => document.body.innerText.includes('Play your seat in this tab?') && document.body.innerText.includes('Take a seat'));
  if (await two.evaluate(() => document.querySelector('.seat-mine') !== null)) throw new Error('tab 2 took Ann\u2019s seat by itself');
  await shot(two, 'tabs-second-tab');
  await typeInto(two, 'Your name', 'Bo');
  await clickButton(two, 'Join');
  await waitFor(two, 'tab 2 to be Bo', () => [...document.querySelectorAll('.seats li')].some(li => li.querySelector('.seat-mine') && li.textContent.includes('Bo')));
  await waitFor(one, 'tab 1 to still be Ann', () => [...document.querySelectorAll('.seats li')].some(li => li.querySelector('.seat-mine') && li.textContent.includes('Ann')) && document.body.innerText.includes('Bo'));

  await waitFor(one, 'the spirit list in tab 1', () => [...document.querySelectorAll('select')].some(s => s.textContent.includes('Random')));
  await setSelect(one, 'Spirit', 'River Surges in Sunlight');
  await waitFor(two, 'the spirit list in tab 2', () => [...document.querySelectorAll('select')].some(s => s.textContent.includes('Random')));
  await setSelect(two, 'Spirit', 'Vital Strength of the Earth');
  await waitFor(two, 'Bo spirit chosen in tab 2', () => [...document.querySelectorAll('.seats li')].some(li => li.textContent.includes('Bo') && li.querySelector('img.seat-spirit')?.alt.includes('Vital Strength')));
  await waitFor(one, 'Bo spirit in tab 1', () => [...document.querySelectorAll('.seats li')].some(li => li.textContent.includes('Bo') && li.querySelector('img.seat-spirit')?.alt.includes('Vital Strength')));
  await setSelect(one, 'Board', 'A');
  await setSelect(two, 'Board', 'B');
  await waitFor(one, 'the Start button', () => [...document.querySelectorAll('button')].some(x => x.textContent.trim().startsWith('Start the game') && !x.disabled));
  await clickButton(one, 'Start the game');

  await waitFor(one, 'tab 1 playing Ann', () => document.querySelector('.phase-line.you')?.title.startsWith('Ann ') && document.querySelector('.phase-bar') !== null);
  await waitFor(two, 'tab 2 playing Bo', () => document.querySelector('.phase-line.you')?.title.startsWith('Bo ') && document.querySelector('.phase-bar') !== null);
  if (!(await one.evaluate(() => document.querySelector('.side')?.innerText.includes('River Surges in Sunlight')))) throw new Error('tab 1 does not show River');
  if (!(await two.evaluate(() => document.querySelector('.side')?.innerText.includes('Vital Strength of the Earth')))) throw new Error('tab 2 does not show Vital Strength');

  // a refresh keeps each tab on its own seat
  await one.reload({ waitUntil: 'domcontentloaded' });
  await two.reload({ waitUntil: 'domcontentloaded' });
  await waitFor(one, 'tab 1 still Ann after a refresh', () => document.querySelector('.phase-line.you')?.title.startsWith('Ann ') && document.querySelector('.phase-bar') !== null);
  await waitFor(two, 'tab 2 still Bo after a refresh', () => document.querySelector('.phase-line.you')?.title.startsWith('Bo ') && document.querySelector('.phase-bar') !== null);
  await shot(one, 'tabs-ann');
  await shot(two, 'tabs-bo');

  // tab 2 switches to the browser's other seat (Ann) from the menu
  await two.evaluate(() => document.querySelector('button.menu-button')?.click());
  await two.evaluate(() => [...document.querySelectorAll('.menu-list button')].find(x => x.textContent.startsWith('Play another of my seats'))?.click());
  await waitFor(two, 'the seat chooser in tab 2', () => document.body.innerText.includes('Which of your seats does this tab play?'));
  await two.evaluate(() => [...document.querySelectorAll('button')].find(x => x.textContent.startsWith('Ann'))?.click());
  await waitFor(two, 'tab 2 playing Ann', () => document.querySelector('.phase-line.you')?.title.startsWith('Ann ') && document.querySelector('.phase-bar') !== null);
}
catch (e) {
  failure = e.message;
}
await browser.close();
if (problems.length > 0) console.log('Problems reported by the pages:\n  ' + [...new Set(problems)].join('\n  '));
if (failure || problems.length > 0) { console.log('TABS TEST FAILED' + (failure ? `: ${failure}` : '')); process.exit(1); }
console.log('Tabs test passed');
