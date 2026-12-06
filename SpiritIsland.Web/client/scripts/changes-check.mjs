// What the island animates, worked out from two views of the board and the new log lines (src/changes.ts). No browser: run with `npm run changes`.
import { changesBetween, newLines, schedule } from '../src/changes.ts';
const t = (image, count) => ({ image, count });
const board = o => Object.entries(o).map(([id, tokens]) => ({ id, tokens }));
const check = (name, got, want) => { if (JSON.stringify(got) !== JSON.stringify(want)) { console.log('FAIL', name, JSON.stringify(got)); process.exit(1); } };
const adj = (a, b) => (a === 'A1' && b === 'A2') || (a === 'A2' && b === 'A1');
check('logged move, not adjacent', changesBetween(board({ A1: [t('Dahan', 2)], A5: [] }), board({ A1: [], A5: [t('Dahan', 2)] }), [{ kind: 'move', text: '', move: { image: 'Dahan', from: 'A1', to: 'A5', count: 2 } }], adj),
  [{ kind: 'move', image: 'Dahan', from: 'A1', to: 'A5', count: 2 }]);
check('unlogged neighbour move', changesBetween(board({ A1: [t('Town', 1)], A2: [] }), board({ A1: [], A2: [t('Town', 1)] }), [], adj), [{ kind: 'move', image: 'Town', from: 'A1', to: 'A2', count: 1 }]);
check('appear and vanish', changesBetween(board({ A1: [t('Dahan', 1)], A5: [] }), board({ A1: [], A5: [t('City', 1)] }), [{ kind: 'invaders', text: '', invader: { action: 'build', space: 'A5' } }], adj),
  [{ kind: 'vanish', image: 'Dahan', space: 'A1', count: 1 }, { kind: 'appear', image: 'City', space: 'A5', count: 1 }, { kind: 'invader', action: 'build', space: 'A5' }]);
check('a move already shown is not shown again', changesBetween(board({ A1: [], A5: [t('Dahan', 1)] }), board({ A1: [], A5: [t('Dahan', 1)] }), [{ kind: 'move', text: '', move: { image: 'Dahan', from: 'A1', to: 'A5', count: 1 } }], adj), []);
check('a town destroyed in a ravage and one built next door stay two things', changesBetween(board({ A1: [t('Town', 1)], A2: [] }), board({ A1: [], A2: [t('Town', 1)] }),
  [{ kind: 'invaders', text: '', invader: { action: 'ravage', space: 'A1' } }, { kind: 'invaders', text: '', invader: { action: 'build', space: 'A2' } }], adj),
  [{ kind: 'vanish', image: 'Town', space: 'A1', count: 1 }, { kind: 'appear', image: 'Town', space: 'A2', count: 1 }, { kind: 'invader', action: 'ravage', space: 'A1' }, { kind: 'invader', action: 'build', space: 'A2' }]);
const l = s => [...s].map(text => ({ kind: 'k', text }));
check('new lines', newLines(l('abc'), l('abcde')).map(x => x.text), ['d', 'e']);
check('new lines, front dropped', newLines(l('abc'), l('bcd')).map(x => x.text), ['d']);
check('nothing new', newLines(l('abc'), l('abc')), []);
check('all different', newLines(l('abc'), l('xy')), []);
console.log('changes check passed');

// ---- when and where things are shown ----
{
const sq = (x, y) => [{ x, y }, { x: x + 1, y }, { x: x + 1, y: y + 1 }, { x, y: y + 1 }];
const lands = [{ id: 'A0', terrain: 'Ocean', corners: sq(0, 0), adjacent: ['A1'] }, { id: 'A1', terrain: 'Jungle', corners: sq(1, 0), adjacent: ['A0', 'A2'] }, { id: 'A2', terrain: 'Sands', corners: sq(2, 0), adjacent: ['A1'] }];
const t = (image, x) => ({ image, count: 1, x, y: 0.5 });
const board = o => Object.entries(o).map(([id, tokens]) => ({ id, tokens }));
const fail = (m, s) => { console.log('FAIL', m, JSON.stringify(s)); process.exit(1); };
// explore A1 from the ocean; build in A2 out of the explorer there
const before = board({ A0: [], A1: [], A2: [t('Explorer', 2.2)] });
const after = board({ A0: [], A1: [t('Explorer', 1.5)], A2: [t('Explorer', 2.2), t('Town', 2.7)] });
const s = schedule(before, after, [{ kind: 'appear', image: 'Explorer', space: 'A1', count: 1 }, { kind: 'appear', image: 'Town', space: 'A2', count: 1 },
  { kind: 'invader', action: 'build', space: 'A2' }, { kind: 'invader', action: 'explore', space: 'A1' }], lands, { piece: 700, invader: 900, moveGap: 90 });
const town = s.find(x => x.image === 'Town'), explorer = s.find(x => x.image === 'Explorer');
if (town.kind !== 'emerge' || town.from.x !== 2.2 || town.delay !== 0) fail('town', town);
if (explorer.kind !== 'emerge' || explorer.from.x !== 0.5 || explorer.delay !== 900) fail('explorer from ocean', explorer);
// from a town in the neighbouring land, rather than the ocean
const s2 = schedule(board({ A2: [t('Town', 2.4)] }), after, [{ kind: 'appear', image: 'Explorer', space: 'A1', count: 1 }, { kind: 'invader', action: 'explore', space: 'A1' }], lands, { piece: 700, invader: 900, moveGap: 90 });
if (s2.find(x => x.image === 'Explorer').from.x !== 2.4) fail('explorer from town', s2);
// the source named in the log is used, even when a town is nearer: explorers on a coast come from the ocean
const s3 = schedule(board({ A2: [t('Town', 2.4)] }), after, [{ kind: 'appear', image: 'Explorer', space: 'A1', count: 1 }, { kind: 'invader', action: 'explore', space: 'A1', source: 'A0' }], lands, { piece: 700, invader: 900, moveGap: 90 });
if (s3.find(x => x.image === 'Explorer').from.x !== 0.5) fail('explorer from the ocean the log names', s3);
const s4 = schedule(board({ A2: [t('Town', 2.4)], A1: [] }), after, [{ kind: 'appear', image: 'Explorer', space: 'A1', count: 1 }, { kind: 'invader', action: 'explore', space: 'A1', source: 'A2' }], lands, { piece: 700, invader: 900, moveGap: 90 });
if (s4.find(x => x.image === 'Explorer').from.x !== 2.4) fail('explorer from the town the log names', s4);
console.log('schedule check passed');
}
