# Baseline: random play

Run 2026-12-10 on branch `self-play`: all 37 spirits, board A, no adversary, seeds 1-200, `random` policy, 7,400 games
(43 hit engine bugs, see `engine-bugs.md`, and are left out below). Command:

```
dotnet run --project SpiritIsland.SelfPlay -c Release -- --spirits all --seeds 1-200 --out all200.csv
```

## Cost

- 38 ms per game on average (median 31, max 628), so 7,400 games take about 30 s on 16 workers.
- 33 decisions per game that reach the policy (single-option ones are auto-answered), 5.7 options each on average.
- Search is affordable: flat Monte Carlo at 20 rollouts per option is roughly 1-2 s per decision, about a minute per game.

## Outcome

- **0 wins in 7357 games**, as the author predicted.
- Games end in round 3 to 5. Blighted Island is the usual loss; a spirit destroyed (no presence left) is the other.
- **The official score falls the longer a game lasts** - the finding that changed the search's payoff (see `plan.md`):

| Lost in round | Games | Official score | Invader cards drawn | Dahan | Blight | Spirit destroyed |
|---|---|---|---|---|---|---|
| 1 | 23 | 6.5 | 2 | 6.0 | 1.6 | 100% |
| 2 | 389 | 5.4 | 3 | 5.4 | 2.9 | 99% |
| 3 | 1828 | 2.1 | 4 | 4.4 | 6.4 | 40% |
| 4 | 3691 | 1.0 | 5 | 3.6 | 7.6 | 12% |
| 5 | 1393 | 0.6 | 6 | 3.1 | 8.5 | 9% |
| 6 | 33 | 0.8 | 7 | 3.1 | 9.3 | 6% |

## Per spirit

Sorted by rounds survived. "Destroyed" is the share of games lost because the spirit had no presence left.

| Spirit | Games | Rounds | Official score (sd) | Fear cards | Destroyed | Decisions/game | Options/decision | ms/game |
|---|---|---|---|---|---|---|---|---|
| Stone's Unyielding Defiance | 198 | 4.3 | 0.5 (1.6) | 0.04 | 5% | 31 | 6.7 | 40 |
| Vital Strength of the Earth | 200 | 4.2 | 1.1 (1.7) | 0.06 | 4% | 25 | 6.8 | 35 |
| Towering Roots of the Jungle | 198 | 4.1 | 1.0 (1.5) | 0.14 | 8% | 39 | 7.2 | 37 |
| Wandering Voice Keens Delirium | 200 | 4.1 | 1.2 (1.5) | 0.14 | 8% | 36 | 7.3 | 41 |
| Hearth Vigil | 199 | 4.1 | 3.7 (1.6) | 0.32 | 2% | 41 | 5.5 | 36 |
| Sun Bright Whirlwind | 200 | 4.1 | 0.9 (1.6) | 0.03 | 17% | 30 | 6.3 | 33 |
| Ocean's Hungry Grasp | 192 | 4.0 | 0.7 (1.6) | 0.18 | 6% | 34 | 4.5 | 36 |
| A Spread of Rampant Green | 200 | 4.0 | 0.9 (1.6) | 0.09 | 8% | 33 | 6.9 | 94 |
| Fathomless Mud of the Swamp | 200 | 4.0 | 1.0 (1.6) | 0.17 | 11% | 33 | 6.5 | 34 |
| Ember-Eyed Behemoth | 199 | 4.0 | 0.9 (1.6) | 0.07 | 9% | 38 | 5.2 | 38 |
| Lure of the Deep Wilderness | 200 | 4.0 | 0.8 (1.6) | 0.24 | 14% | 33 | 4.4 | 34 |
| Lightning's Swift Strike | 200 | 4.0 | 0.7 (1.8) | 0.29 | 9% | 32 | 5.1 | 33 |
| Relentless Gaze of the Sun | 200 | 4.0 | 0.8 (1.7) | 0.07 | 11% | 27 | 8.4 | 35 |
| Shadows Flicker Like Flame | 200 | 4.0 | 0.9 (1.6) | 0.28 | 13% | 26 | 6.4 | 33 |
| Shifting Memory Of Ages | 200 | 4.0 | 0.9 (1.7) | 0.04 | 12% | 35 | 5.1 | 35 |
| Eyes Watch from the Trees | 200 | 4.0 | 1.0 (1.7) | 0.27 | 16% | 32 | 5.9 | 36 |
| Bringer of Dreams and Nightmares | 198 | 3.9 | 3.5 (1.4) | 0.69 | 16% | 35 | 4.9 | 49 |
| Breath of Darkness Down Your Spine | 199 | 3.9 | 1.0 (1.7) | 0.29 | 15% | 42 | 6.3 | 51 |
| Rising Heat of Stone and Sand | 199 | 3.9 | 1.1 (1.7) | 0.08 | 17% | 31 | 5.5 | 33 |
| Vengeance as a Burning Plague | 200 | 3.9 | 1.7 (2.0) | 0.19 | 33% | 30 | 5.8 | 33 |
| Keeper of the Forbidden Wilds | 200 | 3.9 | 1.2 (1.9) | 0.10 | 20% | 37 | 4.4 | 37 |
| Starlight Seeks Its Form | 200 | 3.9 | 1.2 (2.0) | 0.01 | 22% | 37 | 4.4 | 35 |
| Devouring Teeth Lurk Underfoot | 200 | 3.8 | 1.4 (2.0) | 0.24 | 24% | 27 | 5.7 | 43 |
| Finder Of Paths Unseen | 181 | 3.8 | 1.3 (1.7) | 0.01 | 29% | 36 | 5.9 | 36 |
| Heart of the Wildfire | 200 | 3.8 | -1.3 (1.6) | 0.07 | 0% | 26 | 5.5 | 37 |
| Dances Up Earthquakes | 200 | 3.8 | 1.6 (2.0) | 0.02 | 33% | 47 | 5.3 | 50 |
| Shroud of Silent Mist | 199 | 3.8 | 1.0 (1.9) | 0.22 | 22% | 30 | 4.7 | 35 |
| Grinning Trickster Stirs Up Trouble | 196 | 3.7 | 1.7 (1.8) | 0.18 | 36% | 34 | 5.5 | 37 |
| Thunderspeaker | 200 | 3.7 | 1.8 (1.9) | 0.07 | 41% | 31 | 5.0 | 34 |
| Many Minds Move as One | 199 | 3.7 | 1.6 (2.1) | 0.07 | 32% | 30 | 6.2 | 35 |
| Downpour Drenches The World | 200 | 3.7 | 1.4 (2.1) | 0.05 | 28% | 34 | 7.5 | 36 |
| Wounded Waters Bleeding | 200 | 3.6 | 0.4 (1.9) | 0.08 | 32% | 37 | 4.3 | 36 |
| River Surges in Sunlight | 200 | 3.5 | 2.1 (2.1) | 0.03 | 45% | 25 | 6.5 | 32 |
| Volcano Looming High | 200 | 3.5 | 2.3 (2.6) | 0.09 | 44% | 30 | 4.2 | 34 |
| Serpent Slumbering Beneath the Island | 200 | 3.1 | 3.5 (2.6) | 0.02 | 66% | 24 | 4.9 | 33 |
| Sharp Fangs Behind the Leaves | 200 | 3.1 | 4.1 (2.5) | 0.11 | 82% | 36 | 4.1 | 34 |
| Fractured Days Split the Sky | 200 | 3.0 | 4.4 (2.6) | 0.00 | 78% | 36 | 5.4 | 36 |
