"""Fits LookaheadPolicy's evaluation weights to self-play data.

Run games with SELFPLAY_FEATURES=<folder> (one .jsonl per game: the evaluation's features at the start of each round, and
the game's result), then: python fit_eval.py <folder> [win] [scale]. It fits a logistic model of winning on the features
(standardized, small L2 penalty, every weight but 'round' kept >= 0: each feature is signed so that more is better),
prints the held-out log-likelihood (a quarter of the games) against always guessing the win rate, the coefficients, and
a SELFPLAY_EVAL string (per-unit coefficients times scale) to play with. Pure Python, no packages.
"""
import json,glob,sys,math,random
d=sys.argv[1]; target=sys.argv[2] if len(sys.argv)>2 else 'win'; scale=float(sys.argv[3]) if len(sys.argv)>3 else 10
rows=[]
for f in glob.glob(d+'/*.jsonl'):
  for line in open(f,encoding='utf-8'):
    j=json.loads(line)
    if j['result'] not in ('Victory','Defeat'): continue
    y = 1 if j['result']=='Victory' else 0
    rows.append((j['f'],y,j['seed']))
names=sorted(k for k in rows[0][0] if k not in ('round',))
names_all=names+['round']
# standardize
n=len(rows)
mu={k:sum(r[0][k] for r in rows)/n for k in names_all}
sd={k:(math.sqrt(sum((r[0][k]-mu[k])**2 for r in rows)/n) or 1) for k in names_all}
X=[[ (r[0][k]-mu[k])/sd[k] for k in names_all] for r in rows]; Y=[r[1] for r in rows]
seeds=sorted(set(r[2] for r in rows)); random.seed(1); test=set(random.sample(seeds,len(seeds)//4))
tr=[i for i,r in enumerate(rows) if r[2] not in test]; te=[i for i,r in enumerate(rows) if r[2] in test]
def fit(idx,lam=0.01,it=600,lr=0.5):
  w=[0.0]*len(names_all); b=0.0
  for _ in range(it):
    gw=[0.0]*len(w); gb=0.0
    for i in idx:
      z=b+sum(wi*xi for wi,xi in zip(w,X[i])); p=1/(1+math.exp(-max(-30,min(30,z)))); e=p-Y[i]
      gb+=e
      for k,xi in enumerate(X[i]): gw[k]+=e*xi
    m=len(idx); b-=lr*gb/m; w=[wi-lr*(g/m+lam*wi) for wi,g in zip(w,gw)]
    w=[wi if (k=='round' or wi>0) else 0.0 for k,wi in zip(names_all,w)]
  return w,b
def ll(w,b,idx):
  s=0
  for i in idx:
    z=b+sum(wi*xi for wi,xi in zip(w,X[i])); p=1/(1+math.exp(-max(-30,min(30,z))))
    s+= math.log(p if Y[i] else 1-p)
  return s/len(idx)
w,b=fit(tr)
base=sum(Y[i] for i in tr)/len(tr)
print(f"rows {n} wins {sum(Y)}  test ll {ll(w,b,te):.4f} vs base {sum(math.log(base if Y[i] else 1-base) for i in te)/len(te):.4f}")
for k,wi in sorted(zip(names_all,w),key=lambda t:-abs(t[1])): print(f"  {k:12} std-coef {wi:+.3f}  per-unit {wi/sd[k]:+.3f}")
w,b=fit(range(n))
print("SELFPLAY_EVAL="+",".join(f"{k}={scale*wi/sd[k]:.3f}" for k,wi in zip(names_all,w) if k!='round'))
