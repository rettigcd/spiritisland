// A smoke test of the multiplayer screens in a real Chrome: two players, each in their own browser context (their own localStorage), make a
// table, join it by its link, choose spirits, start the game and take turns. It fails (exit code 1) if a page reports an error, a request
// fails, or the players do not get as far as the Invader phase.
//
//   dotnet run --project SpiritIsland.Web --urls http://localhost:5080     (in one terminal, with `npm run build` done)
//   npm run smoke                                                         (in SpiritIsland.Web/client)
//
// Environment: SMOKE_URL (default http://localhost:5080/), SMOKE_SHOTS (a folder for screenshots; none by default), CHROME (the browser).
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';

const URL = process.env.SMOKE_URL ?? 'http://localhost:5080/';
const SHOTS = process.env.SMOKE_SHOTS ?? null;
const CHROME = process.env.CHROME ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const ACCESS_TOKEN = process.env.SMOKE_ACCESS_TOKEN ?? 'blue32';
const TURNS = 24;
if (SHOTS) mkdirSync(SHOTS, { recursive: true });

const browser = await puppeteer.launch({ executablePath: CHROME, headless: true, args: ['--no-sandbox'], defaultViewport: { width: 1400, height: 900 } });
const problems = [];
const sleep = ms => new Promise(r => setTimeout(r, ms));

async function player(name) {
  const page = await (await browser.createBrowserContext()).newPage();
  await page.evaluateOnNewDocument(token => localStorage.setItem('accessToken', token), ACCESS_TOKEN);
  page.on('pageerror', e => problems.push(`${name} page error: ${e.message}`));
  page.on('console', m => { if (m.type() === 'error' && !m.text().includes('409 (Conflict)')) problems.push(`${name} console: ${m.text()}`); });
  page.on('requestfailed', r => { if (!r.url().endsWith('/events')) problems.push(`${name} request failed: ${r.url()}`); }); // (a stream is cut when the page closes)
  page.on('response', r => { if (r.status() >= 400 && !(r.status() === 409 && r.url().endsWith('/board'))) problems.push(`${name} HTTP ${r.status()}: ${r.url()}`); });
  return page;
}
const shot = (page, file) => SHOTS ? page.screenshot({ path: `${SHOTS}/${file}.png` }) : Promise.resolve();
const text = page => page.evaluate(() => document.body.innerText);

async function typeInto(page, label, value) {
  const input = await page.evaluateHandle(l => [...document.querySelectorAll('label')].find(x => x.textContent.trim().startsWith(l))?.querySelector('input'), label);
  await input.asElement().click({ clickCount: 3 });
  await input.asElement().type(value);
}
async function clickButton(page, label) {
  const ok = await page.evaluate(l => {
    const b = [...document.querySelectorAll('button')].find(x => x.textContent.trim().startsWith(l) && !x.disabled);
    b?.click();
    return !!b;
  }, label);
  if (!ok) throw new Error(`no enabled button "${label}" on: ${(await text(page)).slice(0, 300)}`);
}
async function setSelect(page, label, value) {
  const ok = await page.evaluate((l, v) => {
    const s = [...document.querySelectorAll('label')].find(x => x.textContent.trim().startsWith(l))?.querySelector('select');
    if (s) { s.value = v; s.dispatchEvent(new Event('change', { bubbles: true })); }
    return !!s;
  }, label, value);
  if (!ok) throw new Error(`no select "${label}"`);
}
/** Waits for a condition in the page, and says which wait it was when it times out. */
async function waitFor(page, what, fn, timeout = 15000) {
  try { await page.waitForFunction(fn, { timeout }); }
  catch { throw new Error(`timed out waiting for ${what}; the page says: ${(await text(page)).slice(0, 250).split(String.fromCharCode(10)).join(" | ")}`); }
}
const stepOf = async page => (await text(page)).match(/Step: (\w+)/)?.[1] ?? null;

/** Clicks the first enabled option of whatever the decision panel offers; false when there is nothing to pick. */
async function takeFirst(page) {
  return page.evaluate(() => {
    const buttons = [...document.querySelectorAll('.decision ul.options button')].filter(x => !x.disabled);
    // in Fast and Slow end the step (the first options are powers, each offered once for every land it could target)
    const title = document.querySelector('.decision h2')?.textContent ?? '';
    const b = (/^(Fast|Slow)/.test(title) ? buttons.find(x => x.textContent.trim() === 'Done') : undefined) ?? buttons[0];
    b?.click();
    return !!b;
  });
}

let failure = null;
// the first calls to a server that has just started are slow (it compiles as it goes): make them before the test starts
await fetch(`${URL}api/options`, { headers: { 'X-Access-Token': ACCESS_TOKEN } }).catch(() => undefined);
const reached = new Set();
try {
  const ann = await player('Ann');
  await ann.goto(URL, { waitUntil: 'domcontentloaded' });
  await ann.waitForSelector('form');
  await clickButton(ann, 'Multi-player');
  await ann.waitForFunction(() => document.body.innerText.includes('Play with others'), { polling: 250 });
  // no table without a name: the button stays disabled for an empty name and for one of only spaces
  const canMake = () => ann.evaluate(() => [...document.querySelectorAll('button')].some(b => b.textContent.trim() === 'Make a table' && !b.disabled));
  if (await canMake()) throw new Error('a table can be made with no name');
  await typeInto(ann, 'Your name', '   ');
  if (await canMake()) throw new Error('a table can be made with a name of only spaces');
  await shot(ann, 'start-multi');
  await typeInto(ann, 'Your name', 'Ann');
  await clickButton(ann, 'Make a table');
  await ann.waitForFunction(() => location.hash.startsWith('#/table/'));
  const id = (await ann.evaluate(() => location.hash)).replace('#/table/', '');
  // inviting is a button on each free seat's line (not on a taken one)
  await waitFor(ann, 'the invite button on the free seat', () => [...document.querySelectorAll('.seats li')].map(li => li.textContent.includes('Invite a player')).join() === 'false,true');

  const bo = await player('Bo');
  await bo.goto(`${URL}#/table/${id}`, { waitUntil: 'domcontentloaded' });
  await bo.waitForFunction(() => document.body.innerText.includes('Take a seat'));
  await typeInto(bo, 'Your name', 'Bo');
  await clickButton(bo, 'Join');

  // Ann's screen must show Bo without being touched: that is the event stream
  await waitFor(ann, "Ann's screen to show Bo (the event stream)", () => document.body.innerText.includes('Bo'));

  await ann.waitForFunction(() => [...document.querySelectorAll('select')].some(s => s.textContent.includes('Random')));
  await setSelect(ann, 'Spirit', 'River Surges in Sunlight');
  await bo.waitForFunction(() => [...document.querySelectorAll('select')].some(s => s.textContent.includes('Random')));
  await setSelect(bo, 'Spirit', 'Vital Strength of the Earth');
  await waitFor(ann, "Ann's screen to show Bo's spirit (the event stream)", () => document.body.innerText.includes('Vital Strength of the Earth'));
  await shot(ann, 'lobby');
  await setSelect(ann, 'Board', 'A');
  // Bo asks for the board Ann has (as if their page had not caught up): refused, with the free boards to choose from
  await waitFor(bo, 'Ann board on Bo page', () => document.querySelector('.seats li .seat-board')?.textContent === 'Board A');
  // the creator can remove a player, and cannot shrink the table below the number of players
  ann.on('dialog', d => void d.accept()); // ("Remove Bo from the table?")
  await ann.select('select[aria-label=\"# of Players\"]', '3');
  await waitFor(ann, 'three seats', () => document.querySelectorAll('.seats li').length === 3);
  const extra = await player('Cy to be removed');
  await extra.goto(`${URL}#/table/${id}`, { waitUntil: 'domcontentloaded' });
  await waitFor(extra, 'the join form for Cy', () => document.body.innerText.includes('Take a seat'));
  await typeInto(extra, 'Your name', 'Cy');
  await clickButton(extra, 'Join');
  await waitFor(ann, 'Cy on Ann page', () => document.querySelectorAll('.seats li')[2]?.textContent.includes('Cy'));
  const two = await ann.evaluate(() => [...document.querySelectorAll('option')].find(o => o.value === '2' && o.textContent.includes('too few'))?.disabled === true);
  if (!two) throw new Error('2 players is still offered with 3 at the table');
  await ann.evaluate(() => [...document.querySelectorAll('.seats li')][2].querySelector('button').click());
  await waitFor(extra, 'Cy to be told', () => document.body.innerText.includes('removed you from this table'));
  await waitFor(ann, 'the seat to be free again', () => document.querySelectorAll('.seats li')[2]?.textContent.includes('(free)'));
  await extra.close();
  await ann.select('select[aria-label=\"# of Players\"]', '2');
  await waitFor(ann, 'two seats again', () => document.querySelectorAll('.seats li').length === 2);

  await waitFor(bo, 'the settings, read-only', () => document.querySelector('.settings-shown')?.textContent.includes('Command the Beasts') && !document.querySelector('.settings select'));
  if (await ann.$('.settings-shown')) throw new Error('the creator sees the read-only settings too');

  await setSelect(bo, 'Board', 'A');
  await waitFor(bo, 'the refusal with the free boards', () => document.querySelector('.board-taken') !== null);
  const offered = await bo.evaluate(() => [...document.querySelectorAll('.board-taken button')].map(x => x.textContent.trim()));
  if (offered.includes('Board A') || !offered.includes('Board B')) throw new Error(`wrong boards offered after a refusal: ${offered.join(', ')}`);
  await shot(bo, 'board-taken');
  await clickButton(bo, 'Board B');
  await waitFor(bo, 'the refusal to go away', () => document.querySelector('.board-taken') === null && document.querySelectorAll('.seats li')[1]?.querySelector('.seat-board')?.textContent === 'Board B');
  await waitFor(ann, 'the Start button to be enabled', () => [...document.querySelectorAll('button')].some(x => x.textContent.trim().startsWith('Start the game') && !x.disabled));
  // the link for another device is a button on the player's own seat line, and on no other
  const seatButtons = await ann.evaluate(() => [...document.querySelectorAll('.seats li')].map(li => li.querySelector('button.seat-link') !== null));
  if (seatButtons.join() !== 'true,false') throw new Error(`the seat link button is on the wrong seat lines: ${seatButtons.join()}`);
  await clickButton(ann, 'Start the game');

  await Promise.all([ann, bo].map(p => p.waitForFunction(() => document.body.innerText.includes('Step:'), { timeout: 15000 })));
  await shot(ann, 'game-ann');
  await shot(bo, 'game-bo');

  // each player sees only their own spirit's panel: the other player's spirit has none
  const panelOf = (page, spirit) => page.evaluate(s => document.querySelector('.side')?.innerText.includes(s) ?? false, spirit);
  if (await panelOf(ann, 'Vital Strength of the Earth')) throw new Error("Ann can see Bo's spirit panel");
  // each player turns their own view of the board
  const lands = page => page.evaluate(() => [...document.querySelectorAll('.island polygon.space')].map(p => p.getAttribute('points')).join(';'));
  const [annBefore, boBefore] = [await lands(ann), await lands(bo)];
  await ann.click('.rotate-board');
  await sleep(500);
  if ((await lands(ann)) === annBefore) throw new Error('the rotate button did not turn the board');
  if ((await lands(bo)) !== boBefore) throw new Error("Ann's rotation turned Bo's board");
  await shot(ann, 'game-ann-turned');
  for (let i = 0; i < 3; ++i) { await ann.click('.rotate-board'); await sleep(200); }

  if (await panelOf(bo, 'River Surges in Sunlight')) throw new Error("Bo can see Ann's spirit panel");
  if (!(await panelOf(ann, 'River Surges in Sunlight'))) throw new Error('Ann cannot see her own spirit panel');
  if (!(await panelOf(bo, 'Vital Strength of the Earth'))) throw new Error('Bo cannot see his own spirit panel');

  // Bo's seat link opened in another browser gives that browser Bo's seat (and the token leaves the address bar)
  const boToken = await bo.evaluate(tableId => [].concat(JSON.parse(localStorage.getItem('si:tables') ?? '{}')[tableId] ?? [])[0]?.token, id);
  if (!boToken) throw new Error('Bo has no seat token saved');
  const bo2 = await player('Bo on another device');
  await bo2.goto(`${URL}#/table/${id}/seat/${boToken}`, { waitUntil: 'domcontentloaded' });
  await bo2.waitForFunction(() => document.body.innerText.includes('Step:'), { timeout: 15000 });
  if (!(await text(bo2)).includes('Bo (you)')) throw new Error("the seat link did not give Bo a seat");
  if ((await bo2.evaluate(() => location.hash)).includes('seat/')) throw new Error('the seat token was left in the address');
  await shot(bo2, 'game-bo-other-device');

  for (let turn = 0; turn < TURNS; ++turn) {
    const page = turn % 2 === 0 ? ann : bo;
    await takeFirst(page);
    await sleep(700);
    for (const p of [ann, bo]) { const step = await stepOf(p); if (step) reached.add(step); const round = Number((await text(p)).match(/Round (\d+)/)?.[1] ?? 0); if (1 < round) reached.add('a second round'); }
  }
  await shot(ann, 'later-ann');
  await shot(bo, 'later-bo');

  await bo2.close(); // (his seat link on the other device stops working when his seat is handed over)
  // Bo leaves: his seat is handed over with a claim link, the table shows the seat vacant, and a third player takes it and plays on
  bo.on('dialog', d => void d.accept()); // ("Hand your seat over?")
  await bo.evaluate(() => document.querySelector('button.menu-button')?.click());
  await bo.evaluate(() => [...document.querySelectorAll('.menu-list button')].find(x => x.textContent.startsWith('Leave'))?.click());
  await waitFor(bo, "Bo's claim link", () => document.querySelector('.claim-link input') !== null);
  const claimLink = await bo.evaluate(() => document.querySelector('.claim-link input').value);
  if (!claimLink.includes('/claim/')) throw new Error(`not a claim link: ${claimLink}`);
  await waitFor(ann, 'Ann to see the vacant seat (the event stream)', () => document.body.innerText.includes('waiting for a new player'));
  await shot(ann, 'seat-vacant');
  await bo.evaluate(() => [...document.querySelectorAll('.claim-link button')].find(x => x.textContent.startsWith('Done'))?.click());
  await bo.waitForFunction(() => !location.hash.startsWith('#/table/'), { timeout: 10000 }); // Bo is back at the start

  const cy = await player('Cy');
  await cy.goto(claimLink, { waitUntil: 'domcontentloaded' });
  await waitFor(cy, 'the claim page', () => document.body.innerText.includes('Take over a seat'));
  await typeInto(cy, 'Your name', 'Cy');
  await clickButton(cy, 'Take the seat');
  await waitFor(cy, "Cy's game screen", () => document.body.innerText.includes('Cy (you)'));
  await waitFor(ann, 'Ann to see Cy', () => document.body.innerText.includes('Cy') && !document.body.innerText.includes('waiting for a new player'));
  await shot(cy, 'game-cy');
  if (await cy.evaluate(() => location.hash.includes('claim/'))) throw new Error('the claim code was left in the address');

  for (const step of ['Growth', 'Fast'])
    if (!reached.has(step)) throw new Error(`the players never reached the ${step} step (saw: ${[...reached].join(', ')})`);
  // (the Invader phase runs by itself on the server, so it may pass before anyone looks: what matters is that the round went on past Fast)
  if (!['Invaders', 'Slow', 'TimePasses', 'a second round'].some(step => reached.has(step))) throw new Error(`the round never went past Fast (saw: ${[...reached].join(', ')})`);
}
catch (e) {
  failure = e.message;
}
await browser.close();

if (problems.length > 0) console.log('Problems reported by the pages:\n  ' + [...new Set(problems)].join('\n  '));
if (failure || problems.length > 0) {
  console.log('SMOKE TEST FAILED' + (failure ? `: ${failure}` : ''));
  process.exit(1);
}
console.log(`Smoke test passed (steps seen: ${[...reached].join(', ')})`);
