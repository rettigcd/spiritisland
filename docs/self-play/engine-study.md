# Engine study: growth, presence tracks, card plays and innates

Plan step 9. The author's direction (2026-12-10): study just growth, presence tracks, card plays and innates, with the
goal that the policy knows how to maximize Powers played. Which card combinations trigger innates? How much energy
sustains the card plays over time? Explore the growth / card-play space and score strategies by how many (weighted)
Powers are played over the first 4 rounds.

## The measure: power score

`SpiritIsland.SelfPlay/PowerMeter.cs`. Per round:
- each card played counts 1 + cost/2 (0 energy: 1, 1: 1.5, 2: 2, 4: 3): bigger Powers weigh more;
- each innate tier whose elements are met counts 1 (met, not necessarily used: range and targets are not checked).

Rounds 1-4 weigh 1.75, 1.5, 1.25, 1 (earlier Powers mean initiative). The weighted sum is the **power score**. It is
read by watching the game at each decision (cards in play are cleared when time passes, so a round's maximum is what was
played that round), and is written to every CSV: `powers`, `powerCards`, `powerTiers`, and `powersByRound`
("cardPoints/tiers" per round, unweighted).

### Does it mean anything?

All 37 spirits, seeds 1-200:

| Policy | Power score | Cards | Innate tiers | Invader cards out | Wins |
|---|---|---|---|---|---|
| `random` | 10.0 | 7.3 | 2.7 | 4.84 | 0 |
| `rules2` | 15.0 | 10.6 | 4.4 | 5.25 | 1 |
| `rules3` | 21.4 | 14.1 | 7.3 | 6.00 | 101 |

It ranks the policies as their results do. Within one spirit (`rules3`), a game's power score correlates with its outcome
at 0.29 on average (0.03 to 0.73 by spirit): the engine is part of playing well, the board is the rest.

## The search

`--openings --payoff powers --opening-rounds 4` (`Openings.cs`): a beam search over growth, presence placement, card
plays and card draws (minor or major, which card to keep or forget) in rounds 1-4, every other decision played by
`--policy`. Options are scored by rollouts that stop at the end of round 4 and score the power score of the whole line.
Presence options are tried once per track slot (the land matters little to the engine). Example, River seed 1 (beam 2,
4 rollouts): best line 28.25 against `rules3`'s own 27.25.

## The static table

`--engine-table` (`EngineTable.cs`) writes `engine-table.md`: per spirit, both presence tracks slot by slot, the
starting hand (cost, speed, elements), the energy needed to play the k cheapest cards, and for each innate tier the
smallest sets of starting cards whose elements reach it. This answers "which card combos trigger innates" for the
starting hand: e.g. River reaches Massive Flooding's first tier with any 2 of its 4 cards and its second with any 3;
Lightning needs 3 cards for its first tier, and its third and fourth tiers are out of reach from cards alone.
**74 of the 215 innate tiers can't be reached from the starting hand alone**: they need elements from the tracks or
from new cards, so for those spirits which track slots to uncover, and which cards to gain, is part of the innate plan.
