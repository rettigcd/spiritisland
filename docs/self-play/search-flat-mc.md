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
