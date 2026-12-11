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

## What the best lines do (all spirits, 8 seeds each)

`--openings --payoff powers --opening-rounds 4 --rollouts 4 --beam 4 --final 16`, 293 of 296 searches (18 minutes; 3
failed on engine bugs, see `engine-bugs.md`). **The search's best line averages 31.2 power points against `rules3`'s
21.5**, ahead for every spirit: from +3.9 (Rising Heat) to +23.7 (Serpent); A Spread of Rampant Green +18.9, Volcano
+18.5, Fractured Days +18.0, Ocean +17.7. Compared with `rules3`'s own line, averaged over spirits:

| Over rounds 1-4 | `rules3` | best line |
|---|---|---|
| cards played | 8.8 | 10.3 |
| their total cost | 8.6 | 11.6 |
| reclaims | 1.1 | 1.0 |
| minors / majors drawn | 1.6 / 0.7 | 1.2 / 0.5 |
| presence from card-play / energy track | 1.8 / 1.2 | 1.7 / 1.3 |

The averages hide the spirits: the track choice flips by spirit (Bringer card-play 3.1 -> 0.1 and energy 0 -> 2.5; Many
Minds energy 3.6 -> 0 and card-play 1 -> 2; Vital Strength card-play 4 -> 2.2), and Serpent gains by drawing Majors (card
cost 4.8 -> 20.8). So one rule won't do; it has to be per spirit.

## Does a better engine win games? (`eng:<n>`)

`eng:4` (`EnginePolicy.cs`): in rounds 1-4 every engine decision (growth, presence track, card play, card draw) is
taken by 4 rollouts per option that stop at the end of round 4 and score the power score; everything else is `rules3`'s.
All spirits, seeds 1-50, against `rules3` (same table): **power score 21.5 -> 28.4, better in 1,069 games and worse in
685, rounds 5.02 -> 5.26, invader cards 6.05 -> 6.28, wins 31 -> 33.** So yes: playing the engine for powers early pays
off in the game's real outcome, for most spirits (Keeper +30 net games, Ocean +26, Wounded Waters +26, Devouring Teeth
5 -> 10 wins). A few lose (Lightning -13, Stone -7, Eyes Watch -4): for them the measure misses something (Lightning's
speed, Eyes Watch's fear) or the weights are off.

## How much energy sustains the card plays? (`rules3`, all spirits, seeds 1-400)

Every CSV now has an `energyByRound` column: per round, energy income from the track, energy spent on cards, energy
left at the round's last decision, and cards played against card plays allowed. Summed over rounds 1-4, `rules3`:

| Spirit | track income | spent | left after r4 | played / allowed |
|---|---|---|---|---|
| Keeper of the Forbidden Wilds | 7.8 | 12.8 | 0.4 | 8.0 / 10.9 |
| Lightning's Swift Strike | 4.0 | 8.0 | 0.1 | 10.3 / 15.1 |
| Shadows Flicker Like Flame | 0.0 | 5.4 | 0.5 | 7.6 / 11.0 |
| Thunderspeaker | 3.9 | 5.8 | 0.2 | 5.7 / 8.7 |
| Volcano Looming High | 13.8 | 11.4 | 8.0 | 4.8 / 4.9 |
| Stone's Unyielding Defiance | 12.7 | 10.4 | 5.5 | 5.4 / 5.4 |
| Downpour Drenches The World | 3.9 | 2.2 | 5.6 | 4.3 / 4.4 |
| Many Minds Move as One | 5.8 | 1.9 | 4.7 | 7.9 / 7.9 |

(Income counts the energy track only; growth's "gain energy" shows in spent + left.) Read naively, the first four are
short of energy (none left, card plays unused) and the last four short of card plays (energy piling up, every play used).
**Tested, and wrong:** flipping the track rule for six of them (Keeper, Lightning, Shadows, Thunderspeaker to prefer
energy slots; Volcano and Stone to prefer card-play slots) loses badly on the real outcome: better in 617 games, worse in
1,585 (Lightning 47 / 334, Shadows 56 / 335). Taking energy slots leaves Lightning or Shadows with one card play a round and
energy unused (Shadows 12 left after round 4); taking card-play slots leaves Volcano short of energy. Unused card plays don't
mean energy is the limit: those spirits play cheap cards in the spare plays. So the answer to the author's question is not
a fixed ratio per spirit but the balance over time: which track to take *when*. That is what `eng` decides by search and
`rules3`'s fixed preference can't.
