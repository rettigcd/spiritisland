// In a solo game, in a real Chrome: a notice (a fear card, the island blighted, Command the Beasts) that arrives in the log is shown in a dialog that
// stays until the player presses OK, one at a time and in order, and is not shown again. The server's reply is altered in the browser to add the
// notices, since they happen rarely in a real game. Run against a server like table-smoke.mjs (SMOKE_URL, SMOKE_SHOTS, CHROME as there).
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
try {
  const page = await browser.newPage();
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await page.evaluateOnNewDocument(token => {
    localStorage.setItem('accessToken', token);
    const real = window.fetch;
    window.fetch = async (...args) => {
      const res = await real(...args);
      if (!window.addNotices) return res;
      const body = await res.clone().json().catch(() => null);
      if (!body?.log) return res;
      body.log.push({ kind: 'fear-blight', text: 'Fear card: Test Fear', notice: { title: 'Fear card: Test Fear', body: '1 : Do the first thing\n2 : Do the second thing' } });
      body.log.push({ kind: 'bad', text: 'Blighted', notice: { title: 'The island is blighted: Test Blight', body: 'Everything is worse.' } });
      // and a Dahan moves from one land to another, which the island must not show until the notices have been read
      const from = body.view.spaces.find(s => /^[A-H][1-8]$/.test(s.id) && s.tokens.some(t => t.image === 'Dahan'));
      const to = body.view.spaces.find(s => /^[A-H][1-8]$/.test(s.id) && s !== from && !s.tokens.some(t => t.image === 'Dahan'));
      const [dahan] = from.tokens.splice(from.tokens.findIndex(t => t.image === 'Dahan'), 1);
      to.tokens.push({ ...dahan, x: dahan.x + 0.3, y: dahan.y + 0.2 });
      body.log.push({ kind: 'move', text: 'Dahan moved', move: { image: 'Dahan', from: from.id, to: to.id, count: dahan.count } });
      window.addNotices = false;
      return new Response(JSON.stringify(body), { status: res.status, headers: res.headers });
    };
  }, ACCESS_TOKEN);
  await page.goto(URL, { waitUntil: 'domcontentloaded' });
  await page.waitForFunction(() => [...document.querySelectorAll('form option')].some(o => o.value.startsWith('River')), { timeout: 40000 });
  await page.select('form select', 'River Surges in Sunlight');
  await sleep(300);
  await page.click('form button[type=submit]');
  await page.waitForSelector('.decision ul.options button', { timeout: 20000 });
  await sleep(800);
  if (await page.$('dialog.notice-dialog')) throw new Error('a notice was shown before anything happened');

  const board = () => page.evaluate(() => [...document.querySelectorAll('svg.island g[data-space]')].filter(g => !g.querySelector('polygon')).map(g => g.getAttribute('data-space') + ':' + g.querySelectorAll('image').length).sort().join(' '));
  const before = await board();
  await page.evaluate(() => { window.addNotices = true; document.querySelector('.decision ul.options button:not([disabled])').click(); });
  await page.waitForSelector('dialog.notice-dialog[open]', { timeout: 8000 });
  const first = await page.evaluate(() => ({ title: document.querySelector('.notice-dialog h2').textContent, more: document.querySelector('.notice-actions .muted')?.textContent ?? '' }));
  if (first.title !== 'Fear card: Test Fear' || !first.more.includes('1 more')) throw new Error(`the first notice is wrong: ${JSON.stringify(first)}`);
  if (SHOTS) await page.screenshot({ path: `${SHOTS}/notice.png` });
  // the notice comes first: behind it the board is as it was, and nothing is being animated
  await sleep(1500);
  if ((await board()) !== before) throw new Error('the pieces moved while the notice was waiting');
  if (await page.$('.effects .fx')) throw new Error('an animation was shown while the notice was waiting')

  // it cannot be dismissed by Escape or by a click outside it
  await page.keyboard.press('Escape');
  await page.mouse.click(5, 5);
  await sleep(300);
  if (!(await page.$('dialog.notice-dialog[open]'))) throw new Error('the notice closed without being acknowledged');

  await page.click('.notice-dialog button');
  await page.waitForFunction(() => document.querySelector('.notice-dialog h2')?.textContent.startsWith('The island is blighted'), { timeout: 5000 });
  await page.click('.notice-dialog button');
  // only now does the Dahan move
  await page.waitForSelector('.effects .fx-move', { timeout: 5000 });
  if (await page.$('dialog.notice-dialog')) throw new Error('a notice that was acknowledged is shown again');
  await sleep(2500);
  if ((await board()) === before) throw new Error('the pieces never moved after the notices were read')
}
catch (e) {
  failure = e.message;
}
await browser.close();
if (failure) { console.log(`NOTICES TEST FAILED: ${failure}`); process.exit(1); }
console.log('Notices test passed');
