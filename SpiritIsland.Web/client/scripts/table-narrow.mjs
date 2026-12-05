// The table page at a phone's width, in a real Chrome: nothing may be wider than the screen, and each setting's input is on its label's line.
// Run against a server like table-smoke.mjs (SMOKE_URL, SMOKE_SHOTS, CHROME as there).
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';

const URL = process.env.SMOKE_URL ?? 'http://localhost:5080/';
const SHOTS = process.env.SMOKE_SHOTS ?? null;
const CHROME = process.env.CHROME ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const ACCESS_TOKEN = process.env.SMOKE_ACCESS_TOKEN ?? 'blue32';
if (SHOTS) mkdirSync(SHOTS, { recursive: true });

const browser = await puppeteer.launch({ executablePath: CHROME, headless: true, args: ['--no-sandbox'] });
let failure = null;
try {
  await fetch(`${URL}api/options`, { headers: { 'X-Access-Token': ACCESS_TOKEN } }).catch(() => undefined);
  const page = await browser.newPage();
  await page.setViewport({ width: 360, height: 780, isMobile: true, hasTouch: true });
  await page.evaluateOnNewDocument(token => localStorage.setItem('accessToken', token), ACCESS_TOKEN);
  await page.goto(URL, { waitUntil: 'domcontentloaded' });
  await page.waitForSelector('form');
  await page.evaluate(() => [...document.querySelectorAll('button')].find(b => b.textContent.trim() === 'Multi-player').click());
  await page.waitForSelector('input[type=text]');
  await page.type('input[type=text]', 'Alexandra');
  await page.evaluate(() => [...document.querySelectorAll('button')].find(b => b.textContent.trim() === 'Make a table').click());
  await page.waitForSelector('.settings select');
  // an adversary shows the Level row too
  await page.evaluate(() => {
    const s = [...document.querySelectorAll('.settings label')].find(l => l.textContent.trim().startsWith('Adversary')).querySelector('select');
    s.value = [...s.options].map(o => o.value).filter(v => v).sort((a, b) => b.length - a.length)[0];
    s.dispatchEvent(new Event('change', { bubbles: true }));
  });
  await page.waitForFunction(() => document.body.innerText.includes('Level'), { polling: 250 });
  await page.select('select[aria-label="# of Players"]', '4');
  await page.waitForFunction(() => document.querySelectorAll('.seats li').length === 4, { polling: 250 });
  await page.evaluate(() => {
    const s = [...document.querySelectorAll('label')].find(l => l.textContent.trim().startsWith('Spirit')).querySelector('select');
    s.value = 'Serpent Slumbering Beneath the Island';
    s.dispatchEvent(new Event('change', { bubbles: true }));
  });
  await page.waitForFunction(() => document.querySelector('.seats img.seat-spirit')?.alt.includes('Serpent'), { polling: 250 });
  if (SHOTS) await page.screenshot({ path: `${SHOTS}/narrow-table.png`, fullPage: true });
  // aspects are checkboxes, several at once; one that replaces the same thing as a ticked one cannot be ticked
  await page.evaluate(() => {
    const s = [...document.querySelectorAll('label')].find(l => l.textContent.trim().startsWith('Spirit')).querySelector('select');
    s.value = "Lightning's Swift Strike";
    s.dispatchEvent(new Event('change', { bubbles: true }));
  });
  const box = name => `[...document.querySelectorAll('.aspects label')].find(l => l.textContent.trim() === '${name}')?.querySelector('input')`;
  for (const name of ['Wind', 'Pandemonium']) {
    await page.waitForFunction(`${box(name)}?.disabled === false`, { polling: 250 });
    await page.evaluate(`${box(name)}.click()`);
    await page.waitForFunction(`${box(name)}.checked && !${box(name)}.disabled`, { polling: 250 });
  }
  await page.waitForFunction(`${box('Wind')}.checked && ${box('Sparking')}.disabled`, { polling: 250 });
  if (SHOTS) await page.screenshot({ path: `${SHOTS}/narrow-aspects.png`, fullPage: true });
  // the asterisk stays on the name's line
  const oneLine = await page.evaluate(() => { const m = document.querySelector('.seat-mine'); return m.getBoundingClientRect().top < m.previousElementSibling.getBoundingClientRect().bottom - 2; });
  if (!oneLine) throw new Error('the asterisk is not on the line of the name');
  const found = await page.evaluate(() => {
    const width = document.documentElement.clientWidth;
    const wide = [...document.querySelectorAll('main *')].filter(e => width + 1 < e.getBoundingClientRect().right)
      .map(e => `${e.tagName.toLowerCase()} "${e.textContent.trim().slice(0, 30)}"`);
    const split = [...document.querySelectorAll('.settings label')].filter(l => {
      const input = l.querySelector('select, input').getBoundingClientRect();
      const text = document.createRange();
      text.selectNodeContents(l.firstChild);
      const label = text.getBoundingClientRect();
      return label.bottom <= input.top || input.bottom <= label.top; // one above the other
    }).map(l => l.firstChild.textContent.trim());
    // the four seats are on one row
    const rows = new Set([...document.querySelectorAll('.seats li')].map(li => Math.round(li.getBoundingClientRect().top))).size;
    return { scroll: document.documentElement.scrollWidth, width, wide, split, rows };
  });
  console.log(`page ${found.scroll}px wide on a ${found.width}px screen`);
  if (found.width < found.scroll || found.wide.length) throw new Error(`wider than the screen: ${found.wide.slice(0, 5).join(', ')}`);
  if (found.rows !== 1) throw new Error(`the four seats take ${found.rows} rows`);
  if (found.split.length) throw new Error(`label and input not on one line: ${found.split.join(', ')}`);
}
catch (e) {
  failure = e.message;
}
await browser.close();
if (failure) { console.log(`NARROW TEST FAILED: ${failure}`); process.exit(1); }
console.log('Narrow test passed');
