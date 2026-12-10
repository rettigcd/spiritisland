# Openings: River Surges in Sunlight

Board A, no adversary. `--openings --opening-rounds 3`, rollouts by `rules2`, 8 rollouts per option, beam 4, finalists
re-scored with 64 fresh rollouts. 16 seeds, 4 minutes. Scores are invader cards drawn before the loss (a win counts 100).

## What the search finds on its own

Tallied by round over the 16 best lines (growth 1 = reclaim / card / energy; growth 2 = 2 presence at range 1; growth 3 =
card + 1 presence at range 2):

| Round | Growth | Presence taken from |
|---|---|---|
| 1 | growth 2 in 8, growth 3 in 6, growth 1 in 2 | card plays 16, energy 6 |
| 2 | **growth 2 in 12**, growth 3 in 2, growth 1 in 2 | **card plays 21**, energy 1 (4 moved instead) |
| 3 | **growth 1 (reclaim) in 10**, growth 2 in 5, growth 3 in 1 | card plays 8, energy 1 |

- The four uniques (Wash Away, River's Bounty, Boon of Vigor, Flash Floods) are nearly all it plays.
- The best opening beats `rules2`'s own by 1.9 invader cards on average, clearly (2 SE) in all 16 seeds.

## Against the author's strategy (`strategies/River.txt`)

The author: growth 2 in rounds 1-3, presence from the card-play track. Searched with `--only` restricted to exactly that
(lands and cards still searched), same 16 seeds:

- **Agreement:** the free search also takes nearly all presence from the card-play track, and growth 2 in round 2.
  It differs in round 3, where it mostly reclaims. Possibly a horizon effect: `rules2`, which plays everything after the
  opening, reclaims only at 1 card, so the search may take the reclaim while it still controls it.
- **Survival is even:** without the 4 seeds below, the author's line is +0.09 invader cards on average; each side is
  clearly better on some seeds.
- **Only the author's line wins:** its best lines won 5 of 1,024 final rollouts (seeds 1, 7, 8, 15); the free search's
  none. These are the first River wins in any run.

## What this says about the search

Wins at this strength are rare (0.5%), so 8 rollouts per option almost never see one, and the payoff ranks survival first:
the search cannot tell a line that sometimes wins from one that only survives as long. To find winning openings it needs
either far more rollouts at the decisions that matter, or a payoff that rewards progress toward a win (fear, or invaders
cleared) rather than time alone.
