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
- Not yet measured: rules rollouts (`mc:10:rules`), more rollouts per option, and a tree (UCT).
