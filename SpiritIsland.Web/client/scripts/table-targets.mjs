// At a table, in a real Chrome: (1) while playing cards, a card dropped on In play shows there before the rest of the action is done (Lightning's Swift
// Strike plays two cards); (2) a power that can target another spirit draws that spirit's badge beside the player's own, and the power can be dropped
// on it (River's Boon of Vigor onto Lightning). Run against a server like table-smoke.mjs (SMOKE_URL, SMOKE_SHOTS, CHROME as there).
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';

const URL = process.env.SMOKE_URL ?? 'http://localhost:5080/';
const SHOTS = process.env.SMOKE_SHOTS ?? null;
const CHROME = process.env.CHROME ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const ACCESS_TOKEN = process.env.SMOKE_ACCESS_TOKEN ?? 'blue32';
if (SHOTS) mkdirSync(SHOTS, { recursive: true });

const browser = await puppeteer.launch({ executablePath: CHROME, headless: true, args: ['--no-sandbox'], defaultViewport: { width: 1400, height: 900 } });
const problems = [];
const sleep = ms => new Promise(r => setTimeout(r, ms));
const text = page => page.evaluate(() => document.body.innerText);
const shot = (page, file) => SHOTS ? page.screenshot({ path: `${SHOTS}/${file}.png` }) : Promise.resolve();
const LIGHTNING = "Lightning's Swift Strike";

async function player(name) {
  const page = await (await browser.createBrowserContext()).newPage();
  await page.evaluateOnNewDocument(token => localStorage.setItem('accessToken', token), ACCESS_TOKEN);
  page.on('pageerror', e => problems.push(`${name} page error: ${e.message}`));
  page.on('console', m => { if (m.type() === 'error') problems.push(`${name} console: ${m.text()}`); });
  page.on('response', r => { if (r.status() >= 400) problems.push(`${name} HTTP ${r.status()}: ${r.url()}`); });
  return page;
}
async function waitFor(page, what, fn, timeout = 15000) {
  try { await page.waitForFunction(fn, { timeout, polling: 250 }); }
  catch { throw new Error(`timed out waiting for ${what}; the page says: ${(await text(page)).slice(0, 250).split(String.fromCharCode(10)).join(' | ')}`); }
}
async function typeInto(page, label, value) {
  const input = await page.evaluateHandle(l => [...document.querySelectorAll('label')].find(x => x.textContent.trim().startsWith(l))?.querySelector('input'), label);
  await input.asElement().click({ clickCount: 3 });
  await input.asElement().type(value);
}
async function clickButton(page, label) {
  const ok = await page.evaluate(l => { const b = [...document.querySelectorAll('button')].find(x => x.textContent.trim().startsWith(l) && !x.disabled); b?.click(); return !!b; }, label);
  if (!ok) throw new Error(`no enabled button "${label}"`);
}
async function setSelect(page, label, value) {
  await page.evaluate((l, v) => {
    const s = [...document.querySelectorAll('label')].find(x => x.textContent.trim().startsWith(l))?.querySelector('select');
    if (s) { s.value = v; s.dispatchEvent(new Event('change', { bubbles: true })); }
  }, label, value);
}
const decisionTitle = page => page.evaluate(() => document.querySelector('.decision h2')?.textContent ?? '');
const optionTexts = page => page.evaluate(() => [...document.querySelectorAll('.decision ul.options button')].map(b => b.textContent.trim()));
const clickOption = (page, starts) => page.evaluate(s => { const b = [...document.querySelectorAll('.decision ul.options button')].find(x => !x.disabled && x.textContent.trim().startsWith(s)); b?.click(); return !!b; }, starts);
const takeFirst = page => page.evaluate(() => { const b = [...document.querySelectorAll('.decision ul.options button')].find(x => !x.disabled); b?.click(); return !!b; });
const centre = box => ({ x: box.x + box.width / 2, y: box.y + box.height / 2 });
async function drag(page, from, to, whileOver) {
  await page.mouse.move(from.x, from.y);
  await page.mouse.down();
  await page.mouse.move(from.x - 12, from.y + 12, { steps: 4 });
  await page.mouse.move(to.x, to.y, { steps: 12 });
  await sleep(200);
  const seen = whileOver ? await whileOver() : undefined;
  await page.mouse.up();
  return seen;
}

let failure = null;
try {
  await fetch(`${URL}api/options`, { headers: { 'X-Access-Token': ACCESS_TOKEN } }).catch(() => undefined);
  const ann = await player('Ann');
  await ann.goto(URL, { waitUntil: 'domcontentloaded' });
  await ann.waitForSelector('form');
  await clickButton(ann, 'Multi-player');
  await ann.waitForFunction(() => document.body.innerText.includes('Play with others'), { polling: 250 });
  await typeInto(ann, 'Your name', 'Ann');
  await clickButton(ann, 'Make a table');
  await ann.waitForFunction(() => location.hash.startsWith('#/table/'));
  const id = (await ann.evaluate(() => location.hash)).replace('#/table/', '');
  const bo = await player('Bo');
  await bo.goto(`${URL}#/table/${id}`, { waitUntil: 'domcontentloaded' });
  await waitFor(bo, 'the join form', () => document.body.innerText.includes('Take a seat'));
  await typeInto(bo, 'Your name', 'Bo');
  await clickButton(bo, 'Join');
  await waitFor(ann, 'Bo at the table', () => document.body.innerText.includes('Bo'));
  await waitFor(ann, 'the spirit list', () => [...document.querySelectorAll('select')].some(s => s.textContent.includes('Random')));
  await setSelect(ann, 'Spirit', 'River Surges in Sunlight');
  await waitFor(bo, 'the spirit list', () => [...document.querySelectorAll('select')].some(s => s.textContent.includes('Random')));
  await setSelect(bo, 'Spirit', LIGHTNING);
  await waitFor(ann, 'Bo spirit', () => [...document.querySelectorAll('.seats li')].some(li => li.querySelector('img.seat-spirit')?.alt.includes('Lightning')));
  await setSelect(ann, 'Board', 'A');
  await setSelect(bo, 'Board', 'B');
  await waitFor(ann, 'the Start button', () => [...document.querySelectorAll('button')].some(x => x.textContent.trim().startsWith('Start the game') && !x.disabled));
  await clickButton(ann, 'Start the game');
  await Promise.all([ann, bo].map(p => waitFor(p, 'the game', () => document.querySelector('.phase-bar') !== null)));

  // ---- (1) Bo (Lightning: two card plays) plays his first card: it shows in play while the second play is still to choose ----
  for (let i = 0; i < 30 && !(await decisionTitle(bo)).startsWith('Play power card'); ++i) {
    if ((await decisionTitle(bo)).startsWith('Fast')) break;
    await takeFirst(bo);
    await sleep(600);
  }
  if (!(await decisionTitle(bo)).startsWith('Play power card')) throw new Error(`Bo never got to play his cards (decision "${await decisionTitle(bo)}")`);
  await sleep(400);
  const zones = await bo.evaluate(() => [...document.querySelectorAll('.side [data-drop-zone]')].map(z => z.getAttribute('data-drop-zone')));
  const handZone = zones.find(z => /hand/i.test(z)), playZone = zones.find(z => /play/i.test(z));
  const card = await bo.evaluateHandle(zone => [...document.querySelectorAll(`.side [data-drop-zone="${zone}"] button`)].find(x => !x.disabled), handZone);
  if (!card.asElement()) throw new Error('no card in the hand of Bo to play');
  const cardText = await card.asElement().evaluate(b => b.textContent.trim());
  await drag(bo, centre(await card.asElement().boundingBox()), centre(await (await bo.$(`.side [data-drop-zone="${playZone}"]`)).boundingBox()));
  await sleep(1500);
  await shot(bo, 'preview-card-in-play');
  const inPlay = await bo.evaluate(zone => [...document.querySelectorAll(`.side [data-drop-zone="${zone}"] button, .side [data-drop-zone="${zone}"] li`)].map(b => b.textContent.trim()), playZone);
  console.log(`after dropping one card: decision "${await decisionTitle(bo)}"; in play: ${inPlay.join(' | ')}`);
  if (!(await decisionTitle(bo)).startsWith('Play power card')) throw new Error('the action should still wait for the second card');
  if (!inPlay.some(t => t.includes(cardText.replace(/^\d+\s*/, '').slice(0, 12)))) throw new Error(`the card played (${cardText}) does not show in play while the action goes on`);
  await clickOption(bo, 'Done'); // no second card
  await sleep(1000);

  // ---- (2) Ann (River) plays Boon of Vigor, a Fast power that targets any spirit: Bo's badge is drawn beside hers and the card can be dropped on it ----
  for (let i = 0; i < 40; ++i) {
    const title = await decisionTitle(ann);
    if (title.startsWith('Fast') && (await optionTexts(ann)).some(o => o.startsWith('Boon of Vigor'))) break;
    if (title.startsWith('Play power card')) { if (!(await clickOption(ann, 'Boon of Vigor'))) await takeFirst(ann); }
    else if (title.startsWith('Fast') || title.startsWith('Slow')) await clickOption(ann, 'Done');
    else await takeFirst(ann);
    if ((await decisionTitle(bo)).startsWith('Fast') || (await decisionTitle(bo)).startsWith('Slow')) await clickOption(bo, 'Done');
    await sleep(600);
  }
  if (!(await optionTexts(ann)).some(o => o.startsWith('Boon of Vigor'))) throw new Error(`Ann never had Boon of Vigor to use (decision "${await decisionTitle(ann)}")`);
  await sleep(500);
  const others = await ann.evaluate(() => [...document.querySelectorAll('.side .spirit-badge.other')].map(b => b.getAttribute('data-drop-spirit')));
  console.log(`other spirits' badges beside Ann's: ${others.join(', ')}`);
  if (!others.includes(LIGHTNING)) throw new Error('no badge for Lightning beside the badge of Ann');
  await shot(ann, 'boon-badges');
  const boon = await ann.evaluateHandle(() => [...document.querySelectorAll('.side *')].filter(e => [...e.childNodes].some(n => n.nodeType === 3 && n.textContent.includes('Boon of Vigor'))).map(e => e.closest('button, li') ?? e)[0]);
  const target = await ann.evaluateHandle(name => [...document.querySelectorAll('.side .spirit-badge.other')].find(b => b.getAttribute('data-drop-spirit') === name), LIGHTNING);
  const before = await optionTexts(ann);
  const ring = await drag(ann, centre(await boon.asElement().boundingBox()), centre(await target.asElement().boundingBox()),
    () => ann.evaluate(() => document.querySelector('.side .spirit-badge.other.drop-over') !== null));
  await sleep(1500);
  await shot(ann, 'boon-dropped');
  const after = await optionTexts(ann);
  console.log(`Boon dropped on Lightning's badge (marked while over it: ${ring}); Boon still offered: ${after.some(o => o.startsWith('Boon of Vigor'))}`);
  if (!ring) throw new Error('the badge did not show it could take the drop');
  if (after.some(o => o.startsWith('Boon of Vigor')) && before.join() === after.join()) throw new Error('dropping the Boon on the badge of Lightning did nothing');
}
catch (e) {
  failure = e.message;
}
await browser.close();
if (problems.length > 0) console.log('Problems reported by the pages:\n  ' + [...new Set(problems)].join('\n  '));
if (failure || problems.length > 0) { console.log('TARGETS TEST FAILED' + (failure ? `: ${failure}` : '')); process.exit(1); }
console.log('Targets test passed');
