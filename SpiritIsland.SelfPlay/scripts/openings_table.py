"""Openings table (docs/self-play/plan.md step 5) from the runner's --openings CSVs.
usage: python openings_table.py <csv> [<csv> ...]   (markdown to stdout)
Per spirit: the best line of each game seed (rank 1) is split into rounds (each Growth pick, which names its group,
starts one) and the choices are tallied: the growth taken, where each presence came from (the track, with the land taken
out), and the cards played. Also how much the best line beats the rollout policy's own line, in invader cards drawn.
"""
import sys, csv, re, math, collections

rows = []
for f in sys.argv[1:]:
    with open(f, newline='', encoding='utf-8') as fh:
        rows += list(csv.DictReader(fh))

LAND = re.compile(r' => \S+$'); DUP = re.compile(r' \[\d+\]$')
abstract = lambda p: DUP.sub('', LAND.sub('', p.strip()))

def rounds_of(picks):
    out = []
    for p in picks:
        if '(group:' in p or p.startswith('Select Growth') or not out and not out:
            if '(group:' in p: out.append([p]); continue
        if out: out[-1].append(p)
    return out

def growth_name(p):
    m = re.match(r'(.*?) \(group: (.*)\)', p)
    return (m.group(2) if m else p)

by = collections.defaultdict(lambda: collections.defaultdict(list))
for r in rows:
    by[r['spirit']][int(r['gameSeed'])].append(r)

def tally(items, k=2):
    c = collections.Counter(items); n = len(items)
    return '; '.join(f'{v}/{n} {x}' for x, v in c.most_common(k))

print('# Openings\n')
print('Best opening per spirit, from the beam search over the first three rounds (`--openings --opening-rounds 3`), one search per\n'
      'game seed; counts are seeds. "Growth" is the group of growth actions taken; "presence" is where each presence came from\n'
      '(the land is taken out); "cards" are the cards played that round (an empty round plays none). "gain" is how many invader\n'
      'cards the best line survives beyond the rollout policy\'s own opening (clearly: by more than 2 standard errors).\n')
for spirit in sorted(by):
    games = by[spirit]; n = len(games)
    best = {}; gain = []; clear = 0
    for seed, lines in games.items():
        lines.sort(key=lambda r: int(r['rank']))
        b = lines[0]; own = next(l for l in lines if l['own'] == '1')
        best[seed] = [x.strip() for x in b['picks'].split(' | ')]
        d = float(b['cards']) - float(own['cards']); se = math.hypot(float(b['se']), float(own['se']))
        gain.append(d); clear += d > 2 * se
    print(f'## {spirit}\n')
    print(f'{n} seeds; the best opening beats the policy\'s own by {sum(gain)/n:+.2f} invader cards on average, clearly in {clear} of {n}.\n')
    print('| Round | Growth | Presence from | Cards played |')
    print('|---|---|---|---|')
    rs = {s: rounds_of(b) for s, b in best.items()}
    for ri in range(3):
        have = {s: r[ri] for s, r in rs.items() if ri < len(r)}
        if not have: continue
        growth = [growth_name(r[0]) for r in have.values()]
        pres, cards = [], []
        for r in have.values():
            for p in r[1:]:
                if p == 'Done': continue
                a = abstract(p)
                if '$' in a: cards.append(re.sub(r' \$\d+ \(\w+\)$', '', a))   # a card: "Title $cost (Speed)"
                else: pres.append(a)
        cc = collections.Counter(cards); pc = collections.Counter(pres)
        per = len(have)
        print(f'| {ri+1} | {tally(growth)} | ' + ', '.join(f'{v/per:.1f} x {x}' for x, v in pc.most_common(3)) + ' | '
              + ', '.join(f'{v/per:.1f} x {x}' for x, v in cc.most_common(5)) + ' |')
    print()
