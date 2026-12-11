# Search: flat Monte Carlo

Run 2026-12-10 on branch `self-play`: 3 spirits, board A, no adversary, seeds 1-32, policy `mc:10` (10 random rollouts per
option, unseen cards reshuffled in each), compared with `random` and `rules` on the same 96 games. Command:

```
dotnet run --project SpiritIsland.SelfPlay -c Release -- --spirits "River Surges in Sunlight,Lightning's Swift Strike,Vital Strength of the Earth" --seeds 1-32 --policy mc:10 --timeout 1200
```

| Spirit | Policy | Wins | Rounds | Official score | Fear cards | Better than random / worse (same seed) |
|---|---|---|---|---|---|---|
| Lightning's Swift Strike | random | 0 | 4.2 | 0.5 | 0.41 | - |
| Lightning's Swift Strike | rules | 0 | 4.3 | 1.0 | 0.88 | 22 / 10 |
| Lightning's Swift Strike | mc:10 | 0 | 5.3 | 1.8 | 2.25 | 32 / 0 |
| River Surges in Sunlight | random | 0 | 3.8 | 1.6 | 0.03 | - |
| River Surges in Sunlight | rules | 0 | 4.4 | 1.6 | 0.25 | 19 / 7 |
| River Surges in Sunlight | mc:10 | 0 | 5.6 | 2.8 | 0.75 | 32 / 0 |
| Vital Strength of the Earth | random | 0 | 4.4 | 1.0 | 0.09 | - |
| Vital Strength of the Earth | rules | 0 | 5.0 | 1.0 | 0.28 | 21 / 7 |
| Vital Strength of the Earth | mc:10 | 0 | 6.7 | 3.6 | 1.25 | 32 / 0 |
| All three | random | 0 | 4.1 | 1.0 | 0.18 | - |
| All three | rules | 0 | 4.6 | 1.2 | 0.47 | 62 / 24 |
| All three | mc:10 | 0 | 5.9 | 2.7 | 1.42 | 96 / 0 |

- `mc:10` beats random in **every one** of the 96 games and `rules` in 87 (worse in 9). It survives about 1.75 rounds longer than random and earns about 8 times the fear, but **still wins none**.
- Cost: 99 s a game on average (53 decisions; about 33 ms a rollout), with 16 games at once on 16 cores - 96 games took 12 minutes.
- The official score rises with the search too (1.0 random, 2.7 mc:10): it falls with survival only among weak policies' early losses.

## Rollout policy and successive halving

Same 96 games, compared with `mc:10` (better / worse by the search payoff, same seed):

| Policy | Wins | Rounds | Official score | Fear cards | Better / worse than mc:10 | Time |
|---|---|---|---|---|---|---|
| `mc:10` | 0 | 5.9 | 2.7 | 1.42 | - | 12 min |
| `mc:10:rules` (rollouts by the rules policy) | **5** | **7.1** | **4.2** | 2.17 | **72 / 22** | 15 min |
| `sh:10` (same budget, successive halving) | 0 | 6.0 | 2.4 | 1.49 | 50 / 45 | 10 min |

- **Rules rollouts are the first search to win**: Lightning #13, #16, #18, #24 (fear victories at Terror Level 2, rounds 5-7)
  and Vital Strength #24 (Terror Level 3, round 8). Lightning goes from 5.3 rounds to 6.9; River gains least (5.6 to 6.0).
- **Successive halving makes no difference** at this budget (50 better, 45 worse): with about 6 options a decision and 60
  rollouts, flat search is not wasting much on hopeless options.
- The step 3 numbers move with the policy: "choices that mattered" was 35% / 41% / 43% (River / Lightning / Vital) under
  `mc:10:rules` but 25% / 25% / 30% under `sh:10`. Compare spirits only within one policy and budget.

## More rollouts: `mc:20:rules`

Same 96 games, compared with `mc:10:rules` (95 games in both; River #24 hit an engine error under `mc:20:rules`):

| Spirit | Wins (mc:10:rules / mc:20:rules) | Rounds | Official score | Better / worse |
|---|---|---|---|---|
| Lightning's Swift Strike | 4 / **8** | 6.9 / 6.7 | 5.3 / 6.6 | 14 / 16 |
| River Surges in Sunlight | 0 / 0 | 5.9 / 6.1 | 2.7 / 2.8 | 13 / 18 |
| Vital Strength of the Earth | 1 / 0 | 8.2 / **9.3** | 4.4 / 5.4 | 22 / 9 |
| All three | 5 / **8** | 7.0 / 7.4 | 4.1 / 5.0 | 49 / 43 |

- **Doubling the rollouts still pays, but less than better rollouts did.** Lightning's win rate doubles to 25% (95%: 13%
  to 42%; Lightning #13, #14, #16, #18, #19, #24, #25, #29); Vital Strength survives a round longer. Game by game it is
  nearly even (49 better, 43 worse), so most of the gain is in the games that were already close.
- Cost: 37 minutes for the 96 games against 15 (about 2.5 times, not 2: later, longer games).
- Step 3 under `mc:20:rules`: "choices that mattered" River 39%, Lightning 47%, Vital 51% (35% / 41% / 43% at `mc:10:rules`). More rollouts
  shrink the noise, so more differences pass the 2-SE bar: the measure depends on the budget as well as the policy.

## Threat-aware rollouts: `mc:10:rules2`

Same games, compared with `mc:10:rules` (95 in both; River #31 hit an engine error):

| Spirit | Wins (rules / rules2 rollouts) | Rounds | Official score | Better / worse |
|---|---|---|---|---|
| Lightning's Swift Strike | 4 / 3 | 6.9 / 6.8 | 5.3 / 4.7 | 16 / 16 |
| River Surges in Sunlight | 0 / 0 | 6.0 / **7.7** | 3.0 / 4.7 | 22 / 9 |
| Vital Strength of the Earth | 1 / 0 | 8.2 / 8.7 | 4.4 / 4.8 | 18 / 13 |
| All three | 5 / 3 | 7.05 / **7.75** | 4.2 / 4.7 | 56 / 38 |

- **Better rollouts beat more rollouts for survival:** `mc:10:rules2` survives longer than `mc:20:rules` (7.7 against 7.4
  rounds, better in 53 games, worse in 38) at about half the cost (21 minutes against 37).
- **But it wins less** (3 against 5 and 8). Few wins, so this may be noise, but the direction is plausible: `rules2` aims at
  the land about to Ravage (defence), while Lightning's wins are fear victories that come from hitting many invaders. The
  payoff ranks survival above fear, so the search follows.
- River gains most (+1.7 rounds), Lightning nothing: the threat-aware rules help a defensive spirit, not a fear one.

## Per-spirit rollouts: `mc:10:rules3`

Same games. The rollouts are `rules3`: `rules2` plus each spirit's own extras (`rules-extras.md`): River track, reclaim and
site; Lightning track and reclaim; Vital Strength track. 94 games are in both runs (River #31 hit the woven-land bug in
the `rules2` run; Lightning #6 hit a Sunset's Fire bug in this one, since fixed).

| Spirit | Wins (rules2 / rules3 rollouts) | Rounds | Official score | Better / worse |
|---|---|---|---|---|
| Lightning's Swift Strike | 3 / **7** | 6.9 / 7.0 | 4.8 / 5.5 | 16 / 13 |
| River Surges in Sunlight | 0 / **2** | 7.7 / 7.8 | 4.7 / 5.2 | 20 / 11 |
| Vital Strength of the Earth | 0 / 1 | 8.7 / **9.3** | 4.8 / 5.7 | 19 / 13 |
| All three | 3 / **10** | 7.77 / **8.05** | 4.7 / 5.5 | 55 / 37 |

- **The best search so far**, on every measure: wins (10 of 96, against 3 for `rules2` rollouts and 5 for `rules`), rounds
  and score. Against `mc:10:rules` it is better in 63 games and worse in 30.
- The per-spirit extras that paid alone (`rules3` against `rules2`: 5.27 to 5.55 invader cards) also pay as rollouts.
  The rule "better alone first, then better as rollouts" held.
- River's first wins under search: seeds 3 and 24.
- **Cost and timeouts:** 21 minutes for the 96 games on 16 cores. 10 games (8 River, 2 Vital Strength) passed the
  300-second limit. They were long games that the search was surviving (11-12 invader cards out, 2 of them wins), not
  hangs, and they were rerun with `--timeout 1800` (results above include them). **Search runs need a longer timeout
  now:** better play means longer games.

### With the re-tuned `rules3` (nine extras)

The same 96 games with the greedy per-spirit table (`rules-extras.md`), which plays better alone (5.55 -> 5.80 invader
cards on held-out seeds). Old table (A) against new (B), on the 95 games both finished:

| Spirit | Wins A / B | Rounds A / B | Better / worse (B) |
|---|---|---|---|
| Lightning's Swift Strike | 7 / 7 | 7.00 / 6.97 | 19 / 12 |
| River Surges in Sunlight | 2 / 2 | 7.81 / **8.22** | 19 / 13 |
| Vital Strength of the Earth | 1 / 2 | 9.28 / **9.53** | 17 / 15 |
| All three | 10 / **11** | 8.04 / **8.25** | 55 / 40 |

Better rollouts help the search again, but by less than the extras gained alone: wins barely move, survival is up
0.2 rounds. No errors or timeouts at `--timeout 1800`; 26 minutes on 16 cores.

### More budget: `mc:20:rules3`

The same 96 games with twice the rollouts per option (same rules table as the `mc:10` run above; `--timeout 3600`, no
errors, 63 minutes):

| Spirit | Wins `mc:10` / `mc:20` | Rounds | Better / worse (`mc:20`) |
|---|---|---|---|
| Lightning's Swift Strike | 7 / 6 | 6.91 / 7.34 | 17 / 15 |
| River Surges in Sunlight | 2 / 3 | 8.22 / 8.78 | 14 / 18 |
| Vital Strength of the Earth | 2 / 1 | 9.53 / 10.31 | 15 / 17 |
| All three | 11 / **10** | 8.22 / **8.81** | 46 / 50 |

Twice the budget survives about 0.6 rounds longer but wins no more and is even by payoff. **Budget is not the lever;
rollout quality is** (each better `rules3` table helped). UCT is not worth building yet; better rules are.
