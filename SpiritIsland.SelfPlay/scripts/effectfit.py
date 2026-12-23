"""Rank options from their measured effects (docs/self-play/features.md, step 5), pure Python.
usage: python effectfit.py <decisions dir> [<decisions dir> ...]
Each searched decision has options, the search's mean score per option, its choice, rules3's pick ('inner'), and the
measured 'effects' per option. A listwise softmax over options is fitted to copy the search's choice: linear, then one
hidden layer. Games are split by seed (FOLD of 4 held out). Reports top-1 agreement with the search and regret (best option's
mean minus the picked option's mean), against rules3 and random, by kind of prompt; prints the linear weights.
"""
import sys, json, glob, math, random, os, re

data = []
names = None
for d in sys.argv[1:]:
    for f in sorted(glob.glob(d + '/*.jsonl')):
        lines = open(f, encoding='utf-8').read().splitlines()
        head = json.loads(lines[0])
        names = head.get('effectNames', names)
        for line in lines[1:]:
            j = json.loads(line)
            if not j.get('effects') or len(j['options']) < 2: continue
            fg = j['f']
            ctx = [fg.get('pool', 0), fg.get('flipped', 0), j['round']]
            X = [list(e) + ctx for e in j['effects']]
            ch = j['options'].index(j['chosen'])
            inner = j['options'].index(j['inner']) if j['inner'] in j['options'] else -1
            kind = re.sub(r'[\d$()/]+', '', j['prompt']).strip()[:28]
            data.append(dict(game=(d, head['seed']), kind=kind, X=X, means=j['means'], ch=ch, inner=inner))
cols = list(names) + ['pool', 'flipped', 'round']
D = len(cols)
print(len(data), 'decisions from', len({r['game'] for r in data}), 'games;', D, 'inputs')

# standardize on all options
allx = [x for r in data for x in r['X']]
mu = [sum(x[i] for x in allx) / len(allx) for i in range(D)]
sd = [math.sqrt(sum((x[i] - mu[i]) ** 2 for x in allx) / len(allx)) or 1 for i in range(D)]
for r in data:
    r['X'] = [[(x[i] - mu[i]) / sd[i] for i in range(D)] for x in r['X']]

games = sorted({r['game'] for r in data}); random.seed(1); random.shuffle(games)
FOLD = int(os.environ.get('FOLD', '0'))
test_games = set(games[FOLD::4])
train = [r for r in data if r['game'] not in test_games]
test = [r for r in data if r['game'] in test_games]
print(len(train), 'train,', len(test), 'test decisions')

def softmax(s):
    m = max(s); e = [math.exp(v - m) for v in s]; z = sum(e); return [v / z for v in e]

class Linear:
    def __init__(self): self.w = [0.0] * D
    def score(self, x): return sum(a * b for a, b in zip(self.w, x))
    def step(self, r, lr, l2):
        s = [self.score(x) for x in r['X']]; p = softmax(s)
        for k, x in enumerate(r['X']):
            g = p[k] - (1 if k == r['ch'] else 0)
            for i in range(D): self.w[i] -= lr * (g * x[i] + l2 * self.w[i])

class MLP:
    def __init__(self, h=8):
        self.h = h; rnd = random.Random(2)
        self.W = [[rnd.gauss(0, 0.3) for _ in range(D)] for _ in range(h)]; self.b = [0.0] * h
        self.v = [rnd.gauss(0, 0.3) for _ in range(h)]
    def hid(self, x): return [math.tanh(sum(a * b for a, b in zip(row, x)) + bb) for row, bb in zip(self.W, self.b)]
    def score(self, x): return sum(a * b for a, b in zip(self.v, self.hid(x)))
    def step(self, r, lr, l2):
        H = [self.hid(x) for x in r['X']]
        s = [sum(a * b for a, b in zip(self.v, h)) for h in H]; p = softmax(s)
        gv = [0.0] * self.h; gW = [[0.0] * D for _ in range(self.h)]; gb = [0.0] * self.h
        for k, (x, h) in enumerate(zip(r['X'], H)):
            g = p[k] - (1 if k == r['ch'] else 0)
            for j in range(self.h):
                gv[j] += g * h[j]
                dz = g * self.v[j] * (1 - h[j] * h[j])
                gb[j] += dz
                row = gW[j]
                for i in range(D): row[i] += dz * x[i]
        for j in range(self.h):
            self.v[j] -= lr * (gv[j] + l2 * self.v[j]); self.b[j] -= lr * gb[j]
            for i in range(D): self.W[j][i] -= lr * (gW[j][i] + l2 * self.W[j][i])

def evaluate(pick, rows):
    agree = regret = n = 0
    for r in rows:
        k = pick(r); agree += k == r['ch']; regret += max(r['means']) - r['means'][k]; n += 1
    return agree / n, regret / n

def fit(model, epochs, lr, l2=1e-4):
    random.seed(3)
    for ep in range(epochs):
        random.shuffle(train)
        for r in train: model.step(r, lr, l2)
    return model

arg = lambda m: (lambda r: max(range(len(r['X'])), key=lambda k: m.score(r['X'][k])))
rnd = random.Random(4)
print('baselines, held out:  random %.3f / %.2f   rules3 %.3f / %.2f   (agreement / regret)' % (
    *evaluate(lambda r: rnd.randrange(len(r['X'])), test),
    *evaluate(lambda r: r['inner'] if r['inner'] >= 0 else 0, test)))
lin = fit(Linear(), int(os.environ.get('EPOCHS', '25')), 0.02)
print('linear     held out: %.3f / %.2f   train %.3f / %.2f' % (*evaluate(arg(lin), test), *evaluate(arg(lin), train)))
mlp = fit(MLP(int(os.environ.get('HIDDEN', '8'))), int(os.environ.get('EPOCHS', '25')), 0.01)
print('hidden %-3d held out: %.3f / %.2f   train %.3f / %.2f' % (mlp.h, *evaluate(arg(mlp), test), *evaluate(arg(mlp), train)))

print('\nlinear weights (standardized inputs; positive = the search prefers options with more of it):')
for w, c in sorted(zip(lin.w, cols), key=lambda t: -abs(t[0]))[:14]: print('  %-18s %+.3f' % (c, w))

print('\nheld out by kind of prompt (n, search agreement for rules3 / linear / hidden):')
kinds = {}
for r in test: kinds.setdefault(r['kind'], []).append(r)
for k, rows in sorted(kinds.items(), key=lambda t: -len(t[1]))[:10]:
    a = evaluate(lambda r: r['inner'] if r['inner'] >= 0 else 0, rows)[0]
    print('  %-30s %4d   %.2f / %.2f / %.2f' % (k, len(rows), a, evaluate(arg(lin), rows)[0], evaluate(arg(mlp), rows)[0]))
