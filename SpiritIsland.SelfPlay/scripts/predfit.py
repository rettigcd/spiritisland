"""Predict an option's effects, and rank options, WITHOUT rollouts (docs/self-play/features.md, 'predict the effects').
usage: venv/Scripts/python predfit.py <decisions dir> [<decisions dir> ...]
Each option is described from what is known before any rollout: the prompt's kind, the words of the option's text (land
labels and card titles removed), the features of the land it names (destination and source), the declared data of the
card it names (cost, speed, target, range, filter, elements), and the game's context. Targets: the measured effects.
 1. How much of the measured effects can be predicted from the description (held-out R^2 per effect)?
 2. Ranking by agreement with the search and regret, by: rules3; a model on the MEASURED effects (an upper bound that
    needs the rollouts); the same model on PREDICTED effects; and a model that goes straight from the description.
Games are split by seed; FOLDS of 4 are rotated.
"""
import sys, json, glob, re, os, math
import numpy as np

LAND = ["explorers", "towns", "cities", "dahan", "ravage", "build", "explore", "dmg", "defend", "gap", "dahanLeft", "dist",
        "presence", "sacred", "blight", "blightAdds", "cascade", "coastal", "feeders", "stoppable"]
ELEM = ["Sun", "Moon", "Fire", "Air", "Water", "Earth", "Plant", "Animal"]
LABEL = re.compile(r"\b([A-F][0-9]+)\b")

rows_meta = []   # per decision
opts = []        # per option: dict
names = None
for d in sys.argv[1:]:
    for f in sorted(glob.glob(d + '/*.jsonl')):
        lines = open(f, encoding='utf-8').read().splitlines()
        if not lines: continue
        head = json.loads(lines[0]); names = head.get('effectNames', names)
        for line in lines[1:]:
            j = json.loads(line)
            if not j.get('effects') or len(j['options']) < 2 or 'lf' not in j: continue
            lands = {l[0]: l[1:] for l in j['lf']['lands']}
            cards = {c['title']: c for c in j['cards']}
            ch = j['options'].index(j['chosen']); inner = j['options'].index(j['inner']) if j['inner'] in j['options'] else 0
            kind = re.sub(r'[\d$()/:]+|\b[A-F]\d\b', '', j['prompt']).strip().lower()[:26]
            rows_meta.append(dict(game=(d, head['seed']), n=len(j['options']), ch=ch, inner=inner, means=j['means']))
            ctx = [j['f'].get('pool', 0), j['f'].get('flipped', 0), j['round'], j['energy'], len(j['hand'])] + list(j['lf']['game'])
            for k, text in enumerate(j['options']):
                opts.append(dict(kind=kind, text=text, lands=lands, cards=cards, ctx=ctx, eff=j['effects'][k], dec=len(rows_meta) - 1))

N = len(opts); E = len(names)
print(len(rows_meta), 'decisions,', N, 'options,', len({r['game'] for r in rows_meta}), 'games')

# ---- vocabulary
def words(o):
    t = o['text']
    for title in o['cards']: t = t.replace(title, ' ')
    t = LABEL.sub(' ', t.replace('=>', ' '))
    return set(re.findall(r'[a-z]{3,}', t.lower()))
from collections import Counter
wc = Counter(w for o in opts for w in words(o)); vocab = [w for w, _ in wc.most_common(70)]
kc = Counter(o['kind'] for o in opts); kinds = [k for k, _ in kc.most_common(24)]
fc = Counter(c['filter'] for o in opts for c in o['cards'].values()); filters = [k for k, _ in fc.most_common(10)]

REACH = os.environ.get('REACH', '1') == '1'
NREACH = 13
TITLES = os.environ.get('TITLES') == '1'
titles = sorted({t for o in opts for t in o['cards']}) if TITLES else []

def describe(o):
    v = []
    v += [1.0 if o['kind'] == k else 0.0 for k in kinds]
    w = words(o); v += [1.0 if x in w else 0.0 for x in vocab]
    labels = [l for l in LABEL.findall(o['text']) if l in o['lands']]
    dest = o['lands'][labels[-1]] if labels else [0] * len(LAND)
    src = o['lands'][labels[0]] if len(labels) > 1 else [0] * len(LAND)
    v += [1.0 if labels else 0.0, 1.0 if len(labels) > 1 else 0.0] + list(dest) + list(src)
    card = next((c for t, c in o['cards'].items() if t in o['text']), None)
    if card:
        rng = re.findall(r'\d+', card['range'])
        v += [1.0, card['cost'], 1.0 if card['speed'] == 'Fast' else 0.0, 1.0 if card['speed'] == 'Slow' else 0.0,
              1.0 if card['target'] == 'Land' else 0.0, int(rng[0]) if rng else 0.0]
        v += [1.0 if card['filter'] == x else 0.0 for x in filters] + [card['elements'].get(e, 0) for e in ELEM]
        v += list(card.get('reach', [0.0] * NREACH)) if REACH else []
    else:
        v += [0.0] * (6 + len(filters) + len(ELEM)) + ([0.0] * NREACH if REACH else [])
    if TITLES:
        v += [1.0 if t in o['text'] else 0.0 for t in titles]
    v += o['ctx']
    return v

X = np.array([describe(o) for o in opts], dtype=np.float64)
Y = np.array([o['eff'] for o in opts], dtype=np.float64)
dec = np.array([o['dec'] for o in opts])
mu, sd = X.mean(0), X.std(0); sd[sd == 0] = 1; X = (X - mu) / sd
ymu, ysd = Y.mean(0), Y.std(0); ysd[ysd == 0] = 1; Yz = (Y - ymu) / ysd
st = np.array([i for i in range(N) if i == 0 or dec[i] != dec[i - 1]]); lens = np.diff(np.append(st, N))
D = X.shape[1]
print('description:', D, 'numbers per option')

games = sorted({r['game'] for r in rows_meta}); rng0 = np.random.default_rng(1); order = rng0.permutation(len(games))
game_of_dec = np.array([games.index(r['game']) for r in rows_meta]); fold_of_game = np.zeros(len(games), int)
for i, g in enumerate(order): fold_of_game[g] = i % 4
fold_of_dec = fold_of_game[game_of_dec]
chosen_row = st + np.array([r['ch'] for r in rows_meta]); inner_row = st + np.array([r['inner'] for r in rows_meta])
means = np.concatenate([r['means'] for r in rows_meta])
best_mean = np.maximum.reduceat(means, st)

def seg_softmax(s, st, lens):
    m = np.maximum.reduceat(s, st); e = np.exp(s - np.repeat(m, lens)); z = np.add.reduceat(e, st)
    return e / np.repeat(z, lens)

def adam(params):
    state = [[np.zeros_like(p), np.zeros_like(p)] for p in params]; t = [0]
    def step(grads, lr):
        t[0] += 1
        for p, g, (m, v) in zip(params, grads, state):
            m *= 0.9; m += 0.1 * g; v *= 0.999; v += 0.001 * g * g
            p -= lr * (m / (1 - 0.9 ** t[0])) / (np.sqrt(v / (1 - 0.999 ** t[0])) + 1e-8)
    return step

class Net:
    """x -> tanh hidden -> outputs (regression: E outputs, MSE; ranking: 1 output, listwise softmax)."""
    def __init__(self, din, hidden, dout, seed=0):
        r = np.random.default_rng(seed)
        self.W1 = r.normal(0, 1 / math.sqrt(din), (din, hidden)); self.b1 = np.zeros(hidden)
        self.W2 = r.normal(0, 1 / math.sqrt(hidden), (hidden, dout)); self.b2 = np.zeros(dout)
        self.step = adam([self.W1, self.b1, self.W2, self.b2])
    def fwd(self, x):
        h = np.tanh(x @ self.W1 + self.b1); return h, h @ self.W2 + self.b2
    def apply(self, g_out, x, h, lr, l2):
        gW2 = h.T @ g_out; gb2 = g_out.sum(0)
        dz = (g_out @ self.W2.T) * (1 - h * h)
        self.step([x.T @ dz + l2 * self.W1, dz.sum(0), gW2 + l2 * self.W2, gb2], lr)

def fit_regression(Xtr, Ytr, hidden, epochs, seed=0, lr=0.003, l2=1e-4):
    net = Net(Xtr.shape[1], hidden, Ytr.shape[1], seed); r = np.random.default_rng(seed)
    for ep in range(epochs):
        idx = r.permutation(len(Xtr))
        for b in range(0, len(idx), 512):
            i = idx[b:b + 512]; h, out = net.fwd(Xtr[i]); net.apply(2 * (out - Ytr[i]) / len(i), Xtr[i], h, lr, l2)
    return net

def fit_ranking(Xtr, st_tr, lens_tr, ch_tr, hidden, epochs, seed=0, lr=0.003, l2=1e-4):
    net = Net(Xtr.shape[1], hidden, 1, seed); r = np.random.default_rng(seed); nd = len(st_tr)
    for ep in range(epochs):
        perm = r.permutation(nd)
        for b in range(0, nd, 256):
            ds = perm[b:b + 256]
            rows = np.concatenate([np.arange(st_tr[d], st_tr[d] + lens_tr[d]) for d in ds])
            l = lens_tr[ds]; s0 = np.concatenate([[0], np.cumsum(l)[:-1]])
            x = Xtr[rows]; h, out = net.fwd(x); p = seg_softmax(out[:, 0], s0, l)
            g = p.copy(); g[s0 + ch_tr[ds]] -= 1
            net.apply((g / len(ds))[:, None], x, h, lr, l2)
    return net

def decisions_of(fold, held):
    return np.where((fold_of_dec == fold) == held)[0]

def rows_of(ds): return np.concatenate([np.arange(st[d], st[d] + lens[d]) for d in ds])

def evaluate(score, ds):
    agree = regret = 0.0
    for d in ds:
        s = score[st[d]:st[d] + lens[d]]; k = int(np.argmax(s))
        agree += (k == chosen_row[d] - st[d]); regret += best_mean[d] - means[st[d] + k]
    return agree / len(ds), regret / len(ds)

HIDDEN = int(os.environ.get('HIDDEN', '64')); EP = int(os.environ.get('EPOCHS', '25'))
bykind = {}
res = {k: [] for k in ['rules3', 'measured', 'predicted', 'direct', 'random']}
r2_sum = np.zeros(E); r2_n = 0
Yz_all = Yz  # measured effects, standardized
for fold in range(int(os.environ.get('FOLDS', '4'))):
    tr_d, te_d = decisions_of(fold, False), decisions_of(fold, True)
    tr_r, te_r = rows_of(tr_d), rows_of(te_d)
    # 1. predict the effects from the description
    reg = fit_regression(X[tr_r], Yz[tr_r], HIDDEN, EP)
    P = reg.fwd(X)[1]
    ss_res = ((P[te_r] - Yz[te_r]) ** 2).sum(0); ss_tot = ((Yz[te_r] - Yz[te_r].mean(0)) ** 2).sum(0)
    r2_sum += 1 - ss_res / np.maximum(ss_tot, 1e-9); r2_n += 1
    # 2a. a ranking model on the measured effects (linear, listwise), reused on the predicted effects
    def sub(ds): return st[ds], lens[ds], chosen_row[ds] - st[ds]
    s_tr, l_tr, c_tr = sub(tr_d); remap = np.concatenate([[0], np.cumsum(l_tr)[:-1]])
    rk = fit_ranking(Yz[tr_r], remap, l_tr, c_tr, 8, EP)
    res['measured'].append(evaluate(rk.fwd(Yz)[1][:, 0], te_d))
    res['predicted'].append(evaluate(rk.fwd(P)[1][:, 0], te_d))
    # 2b. straight from the description
    dr = fit_ranking(X[tr_r], remap, l_tr, c_tr, HIDDEN, EP)
    res['direct'].append(evaluate(dr.fwd(X)[1][:, 0], te_d))
    sc = dr.fwd(X)[1][:, 0]; sm = rk.fwd(Yz)[1][:, 0]
    for d in te_d:
        k = opts[st[d]]['kind']; a = int(np.argmax(sc[st[d]:st[d] + lens[d]])) == chosen_row[d] - st[d]
        b = int(np.argmax(sm[st[d]:st[d] + lens[d]])) == chosen_row[d] - st[d]
        c = (inner_row[d] == chosen_row[d]); bykind.setdefault(k, []).append((a, b, c))
    res['rules3'].append(evaluate(np.where(np.arange(N) == inner_row[dec], 1.0, 0.0), te_d))
    res['random'].append(evaluate(np.random.default_rng(5).random(N), te_d))
    print('fold', fold, {k: tuple(round(x, 3) for x in v[-1]) for k, v in res.items() if v}, flush=True)

print('\nheld-out, mean over folds (agreement with the search / regret):')
for k in ['random', 'rules3', 'measured', 'predicted', 'direct']:
    a = np.mean([x[0] for x in res[k]]); g = np.mean([x[1] for x in res[k]]); print('  %-10s %.3f / %.2f' % (k, a, g))
print('\nhow much of each measured effect the description predicts (held-out R^2):')
for n, r in sorted(zip(names, r2_sum / r2_n), key=lambda t: -t[1]): print('  %-18s %+.2f' % (n, r))

print('\nby kind of prompt, held out (n; rules3 / direct / measured-ceiling):')
for k, v in sorted(bykind.items(), key=lambda t: -len(t[1]))[:9]:
    print('  %-28s %5d   %.2f / %.2f / %.2f' % (k, len(v), np.mean([x[2] for x in v]), np.mean([x[0] for x in v]), np.mean([x[1] for x in v])))
