// Drags in a real Chrome at a table: a growth action dropped on the spirit, and a power card dropped on a land (they are one choice: the action together
// with its target). Run against a server like table-smoke.mjs (SMOKE_URL, SMOKE_SHOTS, CHROME as there). Exit code 1 when a drag does not work.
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

async function player(name) {
  const page = await (await browser.createBrowserContext()).newPage();
  await page.evaluateOnNewDocument(token => localStorage.setItem('accessToken', token), ACCESS_TOKEN);
  page.on('pageerror', e => problems.push(`${name} page error: ${e.message}`));
  page.on('console', m => { if (m.type() === 'error') problems.push(`${name} console: ${m.text()}`); });
  page.on('response', r => { if (r.status() >= 400) problems.push(`${name} HTTP ${r.status()}: ${r.url()}`); });
  return page;
}
async function waitFor(page, what, fn, timeout = 15000) {
  try { await page.waitForFunction(fn, { timeout }); }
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
const takeFirst = page => page.evaluate(() => { const b = [...document.querySelectorAll('.decision ul.options button')].find(x => !x.disabled); b?.click(); return !!b; });
const decisionTitle = page => page.evaluate(() => document.querySelector('.decision h2')?.textContent ?? '');
const stepOf = async page => page.evaluate(() => document.querySelector('.phase-bar')?.dataset.step ?? null);

/** Presses on the middle of `from`, drags to the middle of `to` in a few moves, and lets go. */
async function drag(page, from, to) {
  await page.mouse.move(from.x, from.y);
  await page.mouse.down();
  await page.mouse.move(from.x + 12, from.y + 12, { steps: 3 });
  await page.mouse.move((from.x + to.x) / 2, (from.y + to.y) / 2, { steps: 8 });
  await page.mouse.move(to.x, to.y, { steps: 8 });
  await sleep(150);
  await page.mouse.up();
}
const centre = box => ({ x: box.x + box.width / 2, y: box.y + box.height / 2 });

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
  await setSelect(bo, 'Spirit', 'Vital Strength of the Earth');
  await waitFor(ann, 'Bo\'s spirit', () => document.body.innerText.includes('Vital Strength of the Earth'));
  await setSelect(ann, 'Board', 'A');
  await setSelect(bo, 'Board', 'B');
  await waitFor(ann, 'the Start button', () => [...document.querySelectorAll('button')].some(x => x.textContent.trim().startsWith('Start the game') && !x.disabled));
  await clickButton(ann, 'Start the game');
  await Promise.all([ann, bo].map(p => waitFor(p, 'the game', () => document.querySelector('.phase-bar') !== null)));
  await waitFor(ann, 'the island', () => document.querySelectorAll('svg.island polygon.space').length > 0);

  // ---- 1. a growth action dropped on the spirit (Bo places his starting presence first, then both are in Growth) ----
  for (let i = 0; i < 8 && (await stepOf(ann)) !== 'Growth'; ++i) { await takeFirst(bo); await sleep(600); }
  if ((await stepOf(ann)) !== 'Growth') throw new Error('never reached Growth');
  await sleep(500);

  // press on a growth action's button (the first one is a Growth source), drop it on the spirit's badge
  const growthButton = await ann.evaluateHandle(() => [...document.querySelectorAll('.side button.growth-action.choosable')].filter(b => !b.disabled).sort((a, c) => (c.textContent.includes('Place Presence(2)') ? 1 : 0) - (a.textContent.includes('Place Presence(2)') ? 1 : 0))[0]);
  const badge = await ann.$('.side .spirit-badge');
  if (!badge) throw new Error('no spirit badge');
  const growth = growthButton.asElement();
  if (growth) {
    const before = await decisionTitle(ann);
    const usedBefore = await ann.evaluate(() => document.querySelectorAll('.side .growth li.used').length);
    const from = centre(await growth.boundingBox());
    const to = centre(await badge.boundingBox());
    const islandTop = () => ann.evaluate(() => document.querySelector('svg.island').getBoundingClientRect().top + window.scrollY);
    const topBefore = await islandTop();
    await ann.mouse.move(from.x, from.y);
    await ann.mouse.down();
    await ann.mouse.move(from.x + 12, from.y + 12, { steps: 3 });
    await ann.mouse.move(to.x, to.y, { steps: 10 });
    await sleep(200);
    console.log('while dragging: badge classes =', await ann.evaluate(() => document.querySelector('.spirit-badge')?.className), '| dragging element =', await ann.evaluate(() => [...document.querySelectorAll('.dragging, .drag-ghost, .drag-copy')].map(e => e.className).join(',')));
    await shot(ann, 'drag-growth-during');
    const topDuring = await islandTop();
    const hint = await ann.evaluate(() => document.querySelector('.move-hint')?.textContent ?? null);
    console.log(`island top ${topBefore} -> ${topDuring} while dragging; hint: ${hint}`);
    if (topDuring !== topBefore) throw new Error('the island moved while dragging');
    await ann.mouse.up();
    await sleep(1200);
    const after = await decisionTitle(ann);
    await shot(ann, 'drag-growth');
    const usedAfter = await ann.evaluate(() => document.querySelectorAll('.side .growth li.used').length);
    if (before === after && usedAfter === usedBefore) throw new Error(`dragging a growth action onto the spirit did nothing (still "${after}", ${usedAfter} growth groups used)`);
    console.log(`growth drag: "${before}" -> "${after}"; growth groups used ${usedBefore} -> ${usedAfter}`);
  } else {
    console.log('(no draggable growth action found in the spirit panel: checking the spirit badge is a ready drop site)');
    const ready = await ann.evaluate(() => document.querySelector('.spirit-badge.ready') !== null);
    console.log('badge ready for a drop while a growth action is picked up:', ready);
  }

  // ---- 1b. presence from a track dropped on a land (the growth action just chosen places presence) ----
  await waitFor(ann, 'presence to pick up from a track', () => document.querySelector('.side button.slot-token.pickable') !== null, 10000);
  {
    const slot = await ann.$('.side button.slot-token.pickable');
    const before = await decisionTitle(ann);
    const pickable = await ann.evaluate(() => document.querySelectorAll('.side button.slot-token.pickable').length);
    const from = centre(await slot.boundingBox());
    await ann.mouse.move(from.x, from.y);
    await ann.mouse.down();
    await ann.mouse.move(from.x - 15, from.y + 10, { steps: 4 });
    await sleep(200);
    const land = await ann.evaluate(() => {
      const p = [...document.querySelectorAll('svg.island polygon.space')].find(x => x.classList.contains('destination') || x.classList.contains('choosable'));
      if (!p) return null;
      const r = p.getBoundingClientRect();
      return { x: r.x + r.width / 2, y: r.y + r.height / 2, id: p.parentElement?.getAttribute('data-space') };
    });
    if (!land) { await ann.mouse.up(); throw new Error('while the presence is held no land is marked as a place it can go'); }
    await ann.mouse.move(land.x, land.y, { steps: 12 });
    await sleep(200);
    await ann.mouse.up();
    await sleep(1500);
    await shot(ann, 'drag-presence');
    const after = await decisionTitle(ann);
    const pickableAfter = await ann.evaluate(() => document.querySelectorAll('.side button.slot-token.pickable').length);
    console.log(`presence drag onto ${land.id}: "${before}" -> "${after}"; presence to pick up ${pickable} -> ${pickableAfter}`);
    if (before === after && pickable === pickableAfter) throw new Error('dropping presence from the track on a land did nothing');
  }

  // ---- 1c. a card from the hand dropped on In play (playing cards) ----
  for (let i = 0; i < 25 && !(await decisionTitle(ann)).startsWith('Play power card'); ++i) {
    const title = await decisionTitle(ann);
    if (title.startsWith('Fast') || title.startsWith('Slow')) break; // (it had no card to play)
    if (title.startsWith('Play your cards')) { // playing the cards starts by itself once Growth is done: no button to press
      await sleep(2000);
      if ((await decisionTitle(ann)).startsWith('Play your cards')) throw new Error('playing the cards did not start by itself after Growth');
      continue;
    }
    await takeFirst(ann);
    await sleep(600);
  }
  if ((await decisionTitle(ann)).startsWith('Play power card')) {
    const zones = await ann.evaluate(() => [...document.querySelectorAll('.side [data-drop-zone]')].map(z => z.getAttribute('data-drop-zone')));
    const handZone = zones.find(z => /hand/i.test(z)), playZone = zones.find(z => /play/i.test(z));
    if (!handZone || !playZone) throw new Error(`no hand or In play area (areas: ${zones.join(', ')})`);
    const cardButton = await ann.evaluateHandle(zone => [...document.querySelectorAll(`.side [data-drop-zone="${zone}"] button`)].find(x => !x.disabled), handZone);
    if (!cardButton.asElement()) throw new Error('no card in the hand to play');
    const played = () => ann.evaluate(zone => document.querySelector(`.side [data-drop-zone="${zone}"]`)?.querySelectorAll('button, li').length ?? 0, playZone);
    const before = await played();
    const beforeTitle = await decisionTitle(ann);
    const from = centre(await cardButton.asElement().boundingBox());
    const to = centre(await (await ann.$(`.side [data-drop-zone="${playZone}"]`)).boundingBox());
    await drag(ann, from, to);
    await sleep(1500);
    await shot(ann, 'drag-card-to-play');
    const after = await played();
    const afterTitle = await decisionTitle(ann);
    console.log(`card drag onto In play: cards in play ${before} -> ${after}; "${beforeTitle}" -> "${afterTitle}"`);
    if (after === before && afterTitle === beforeTitle) throw new Error('dropping a card from the hand on In play did nothing');
  } else console.log('(River had no card to play: the hand-to-In-play drag was not tried)');

  // ---- 2. a power card dropped on a land: play on until Bo (Vital Strength) is in the Fast step with Guard the Healing Land to use ----
  const fastOf = page => page.evaluate(() => ({
    step: document.querySelector('.phase-bar')?.dataset.step ?? null,
    prompt: document.querySelector('.decision h2')?.textContent ?? '',
    options: [...document.querySelectorAll('.decision ul.options button')].map(b => b.textContent.trim()),
  }));
  let reached = false;
  for (let i = 0; i < 60 && !reached; ++i) {
    const state = await fastOf(bo);
    if (state.step === 'Fast' && state.options.some(o => o.startsWith('Guard the Healing Land'))) { reached = true; break; }
    const page = i % 2 === 0 ? bo : ann;
    const s = await fastOf(page);
    // in Fast and Slow take Done, so only the power under test is used; everywhere else the first option
    const done = s.prompt.startsWith('Fast') || s.prompt.startsWith('Slow') ? await page.evaluate(() => { const x = [...document.querySelectorAll('.decision ul.options button')].find(y => y.textContent.trim() === 'Done' && !y.disabled); x?.click(); return !!x; }) : false;
    if (!done) await takeFirst(page);
    await sleep(600);
  }
  if (!reached) throw new Error('Bo never reached a Fast step with Guard the Healing Land');
  await sleep(500);

  const before = await fastOf(bo);
  const card = await bo.evaluateHandle(() => [...document.querySelectorAll('.side *')].filter(e => [...e.childNodes].some(n => n.nodeType === 3 && n.textContent.includes('Guard the Healing Land'))).map(e => e.closest('button, li') ?? e)[0]);
  const cardBox = card.asElement() ? await card.asElement().boundingBox() : null;
  if (!cardBox) throw new Error('no Guard the Healing Land card in the panel of Bo');
  const from = centre(cardBox);
  await bo.mouse.move(from.x, from.y);
  await bo.mouse.down();
  await bo.mouse.move(from.x - 15, from.y - 15, { steps: 4 });
  await sleep(200);
  const target = await bo.evaluate(() => {
    // (a land of a neighbouring board can be mostly out of view: take one whose middle is really there to be dropped on)
    for (const p of document.querySelectorAll('svg.island polygon.space')) {
      if (!p.classList.contains('destination') && !p.classList.contains('choosable')) continue;
      const r = p.getBoundingClientRect(), x = r.x + r.width / 2, y = r.y + r.height / 2;
      const id = p.parentElement?.getAttribute('data-space');
      if (document.elementFromPoint(x, y)?.closest('[data-space]')?.getAttribute('data-space') === id) return { x, y, id };
    }
    return null;
  });
  await shot(bo, 'drag-power-during');
  if (!target) throw new Error('while the power card is held no land is marked as a place it can go');
  await bo.mouse.move(target.x, target.y, { steps: 12 });
  await sleep(200);
  await bo.mouse.up();
  await sleep(1500);
  const after = await fastOf(bo);
  await shot(bo, 'drag-power-after');
  console.log(`power drag onto ${target.id}: "${before.prompt}" [${before.options.length} options] -> "${after.prompt}" [${after.options.length} options]`);
  if (JSON.stringify(before.options) === JSON.stringify(after.options) && before.prompt === after.prompt) throw new Error('dropping the power card on a land did nothing');
}
catch (e) {
  failure = e.message;
}
await browser.close();
if (problems.length > 0) console.log('Problems reported by the pages:\n  ' + [...new Set(problems)].join('\n  '));
if (failure || problems.length > 0) { console.log('DRAG TEST FAILED' + (failure ? `: ${failure}` : '')); process.exit(1); }
console.log('Drag test passed');
