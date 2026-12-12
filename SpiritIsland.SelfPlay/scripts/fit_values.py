"""Fit the evaluation to the search's own values (bootstrapping: V(now) ~ what the search expects two phases on).
usage: python fit_values.py <decisions dir> [spirit substring] [lambda]
Target: the chosen option's mean (continuation scores, Evaluate at the horizon, +-100 for a game that ended).
Features: the record's f (Evaluate's features at the decision), less 'round'. Ridge least squares on standardized
features with an intercept; held-out R^2 by game (a quarter of the games), against the current weights' own V(now).
Prints a SELFPLAY_EVAL string (per-unit weights; the intercept is dropped: it does not change a ranking).
"""
import sys, json, glob, math, random

d = sys.argv[1]
want = sys.argv[2] if len(sys.argv) > 2 and sys.argv[2] != '-' else None
lam = float(sys.argv[3]) if len(sys.argv) > 3 else 1.0

rows = []
for fn in glob.glob(d + '/*.jsonl'):
    lines = open(fn, encoding='utf-8').read().splitlines()
    head = json.loads(lines[0])
    sp = head.get('spirit', '')
    if want and want.lower() not in sp.lower(): continue
    for line in lines[1:]:
        r = json.loads(line)
        if len(r['options']) < 2 or r['chosen'] not in r['options']: continue
        y = r['means'][r['options'].index(r['chosen'])]
        if y is None or (isinstance(y, float) and math.isnan(y)): continue
        rows.append((r['f'], y, (fn, head.get('seed'))))
if not rows: sys.exit('no rows')
names = sorted(k for k in rows[0][0] if k != 'round')
n = len(rows)
mu = {k: sum(r[0][k] for r in rows) / n for k in names}
sd = {k: (math.sqrt(sum((r[0][k] - mu[k]) ** 2 for r in rows) / n) or 1) for k in names}
X = [[(r[0][k] - mu[k]) / sd[k] for k in names] for r in rows]
Y = [r[1] for r in rows]
games = sorted(set(r[2] for r in rows)); random.seed(1); random.shuffle(games)
test = set(games[::4])
tr = [i for i, r in enumerate(rows) if r[2] not in test]
te = [i for i, r in enumerate(rows) if r[2] in test]

def solve(idx):
    p = len(names) + 1
    A = [[0.0] * p for _ in range(p)]; b = [0.0] * p
    for i in idx:
        x = X[i] + [1.0]
        for a in range(p):
            b[a] += x[a] * Y[i]
            xa = x[a]
            for c in range(p): A[a][c] += xa * x[c]
    for a in range(p - 1): A[a][a] += lam * len(idx) / 100
    # Gaussian elimination
    M = [A[a] + [b[a]] for a in range(p)]
    for c in range(p):
        piv = max(range(c, p), key=lambda r: abs(M[r][c])); M[c], M[piv] = M[piv], M[c]
        if abs(M[c][c]) < 1e-12: continue
        for r in range(p):
            if r != c:
                f = M[r][c] / M[c][c]
                if f: M[r] = [u - f * v for u, v in zip(M[r], M[c])]
    return [M[a][p] / M[a][a] if abs(M[a][a]) > 1e-12 else 0.0 for a in range(p)]

def r2(w, idx):
    my = sum(Y[i] for i in idx) / len(idx)
    ss = sum((Y[i] - my) ** 2 for i in idx)
    se = sum((Y[i] - sum(a * b for a, b in zip(w, X[i] + [1.0]))) ** 2 for i in idx)
    return 1 - se / ss

w = solve(tr)
# The current weights' own estimate, as a yardstick (scaled to fit, since only the ranking matters to the search).
cur = {k: v for k, v in (kv.split('=') for kv in sys.argv[4].split(','))} if len(sys.argv) > 4 else None
print(f'{want or "all spirits"}: rows {n} games {len(games)} (test {len(test)})  held-out R2 {r2(w, te):.3f}  train {r2(w, tr):.3f}')
w = solve(range(n))
per = {k: w[j] / sd[k] for j, k in enumerate(names)}
for k in sorted(names, key=lambda k: -abs(w[names.index(k)])): print(f'  {k:12} std {w[names.index(k)]:+8.3f}  per-unit {per[k]:+8.3f}')
print('  intercept', round(w[-1] - sum(per[k] * mu[k] for k in names), 2))
print('SELFPLAY_EVAL=' + ','.join(f'{k}={per[k]:.3f}' for k in names))
