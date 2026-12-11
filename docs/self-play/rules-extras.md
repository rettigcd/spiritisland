# Extra rules and per-spirit tuning (`rules3`)

Step 4 of `plan.md`: make the policy play well. `rules2` (threat-aware) is the base. Four extra rules can be switched on
(`rules2+track+reclaim+site+threat`, any subset; `RulesPolicy.Extras`):

- **track**: presence is taken from the card-play track when it can be (`rules2` picks a track at random).
- **reclaim**: reclaim (when growth offers it) as soon as the hand holds fewer affordable cards (cost no more than
  energy plus this turn's income) than the spirit can play. `rules2` reclaims only when the hand is down to one card.
- **site**: placing presence prefers lands that already hold the spirit's presence.
- **threat**: placing presence prefers lands with the most invaders (explorer 1, town 2, city 3).

## Each rule alone (all 37 spirits, seeds 1-200, 7,400 games)

| Policy | Mean rounds | Better / worse than `rules2` (same seed) |
|---|---|---|
| `rules2` | 4.22 | - |
| `+track` | 4.42 | 2930 / 1695 |
| `+reclaim` | 4.25 | 1077 / 835 |
| `+site` | 4.28 | 2667 / 2476 |
| `+threat` | 4.19 | 2473 / 2458 |
| all four | 4.44 | 3867 / 2352 |

The effect differs a lot by spirit, which supports the author's point that each spirit needs its own play.

## Per-spirit tuning

All 16 subsets were run on every spirit. Each spirit's subset was chosen by its mean payoff on seeds 1-200, then checked
on seeds 201-400, which played no part in the choice. The numbers below are from the check, in invader cards out
(roughly rounds survived).
**`rules3`** is `rules2` with each spirit's own subset (`SpiritProfiles.cs`). Over all spirits:

- `rules2` 5.27, all four extras 5.49, **`rules3` 5.55**.
- `rules3` is better than `rules2` in 3,732 of the paired games and worse in 1,913.
- Running `rules3` itself on seeds 201-400 reproduces this exactly.

| Spirit | Extras chosen | `rules2` | `rules3` | all four | Better / worse |
|---|---|---|---|---|---|
| A Spread of Rampant Green | track, reclaim, threat | 5.65 | 6.00 | 5.88 | 116/58 |
| Breath of Darkness Down Your Spine | track, site | 5.55 | 5.66 | 5.67 | 87/69 |
| Bringer of Dreams and Nightmares | reclaim, threat | 5.23 | 5.22 | 5.22 | 70/51 |
| Dances Up Earthquakes | site | 5.13 | 5.15 | 5.02 | 74/85 |
| Devouring Teeth Lurk Underfoot | track, threat | 5.41 | 5.64 | 5.67 | 115/69 |
| Downpour Drenches The World | track | 4.96 | 4.98 | 4.99 | 16/10 |
| Ember-Eyed Behemoth | track | 5.50 | 5.55 | 5.25 | 65/81 |
| Eyes Watch from the Trees | track | 7.12 | 6.94 | 5.89 | 118/54 |
| Fathomless Mud of the Swamp | track | 5.48 | 5.61 | 5.54 | 110/48 |
| Finder Of Paths Unseen | reclaim | 5.50 | 5.49 | 5.58 | 24/18 |
| Fractured Days Split the Sky | track, site | 3.73 | 4.31 | 4.33 | 105/55 |
| Grinning Trickster Stirs Up Troubl | track, reclaim, site | 5.21 | 5.40 | 5.40 | 87/57 |
| Heart of the Wildfire | track | 5.08 | 5.26 | 5.09 | 53/24 |
| Hearth Vigil | track, site | 5.51 | 5.73 | 5.77 | 122/70 |
| Keeper of the Forbidden Wilds | track, reclaim | 5.03 | 5.40 | 5.36 | 117/53 |
| Lightning's Swift Strike | track, reclaim | 5.42 | 5.68 | 5.61 | 124/64 |
| Lure of the Deep Wilderness | track, reclaim, threat | 5.20 | 5.42 | 5.45 | 139/50 |
| Many Minds Move as One | track, reclaim, site | 5.08 | 5.44 | 5.44 | 129/56 |
| Ocean's Hungry Grasp | track, reclaim | 5.52 | 6.03 | 6.51 | 146/40 |
| Relentless Gaze of the Sun | track, reclaim | 5.16 | 5.74 | 5.77 | 137/44 |
| Rising Heat of Stone and Sand | track, reclaim, threat | 5.60 | 6.68 | 6.25 | 142/53 |
| River Surges in Sunlight | track, reclaim, site | 5.45 | 6.10 | 6.10 | 149/37 |
| Serpent Slumbering Beneath the Isl | track, reclaim, site | 4.52 | 5.37 | 5.35 | 103/53 |
| Shadows Flicker Like Flame | track | 5.25 | 5.52 | 5.25 | 114/65 |
| Sharp Fangs Behind the Leaves | track, site, threat | 4.24 | 4.91 | 4.97 | 132/49 |
| Shifting Memory Of Ages | track | 5.21 | 5.38 | 5.30 | 93/66 |
| Shroud of Silent Mist | track, reclaim | 5.14 | 5.30 | 5.31 | 129/57 |
| Starlight Seeks Its Form | track | 5.36 | 5.36 | 5.32 | 0/ |
| Stone's Unyielding Defiance | site, threat | 5.61 | 5.77 | 5.77 | 103/60 |
| Sun Bright Whirlwind | track, site | 5.59 | 6.05 | 6.00 | 139/51 |
| Thunderspeaker | track, reclaim | 4.77 | 5.30 | 5.32 | 150/45 |
| Towering Roots of the Jungle | track, reclaim | 5.45 | 5.88 | 5.92 | 117/60 |
| Vengeance as a Burning Plague | track, site | 5.32 | 5.60 | 5.60 | 91/73 |
| Vital Strength of the Earth | track | 5.90 | 6.15 | 5.82 | 90/61 |
| Volcano Looming High | track, reclaim, threat | 4.87 | 4.84 | 4.71 | 25/22 |
| Wandering Voice Keens Delirium | track, reclaim, site, threat | 5.34 | 5.59 | 5.59 | 132/53 |
| Wounded Waters Bleeding | track, site | 4.87 | 5.03 | 4.97 | 69/50 |


Notes:
- **track** is chosen for 33 of 37 spirits. The exceptions (Bringer, Dances Up Earthquakes, Finder, Stone) want energy.
- Where tuning loses to all four on the check seeds (e.g. Ocean 6.03 against 6.51), the choice was noise on the
  training seeds. These subsets are a starting point. Re-tune when the extras or the engine change.
- None of this is a strategy given by the author: it is learned by self-play, so every spirit is treated the same way.

## Re-tuned on the fixed engine, with `elements` (32 subsets)

Several engine fixes changed play, not just crashes: Bringer's dream rule, Settle Into Hunting-Grounds, and the hidden fear
victories. So the whole matrix was re-run on the fixed engine with a fifth extra, **`elements`**: play the card that
covers most of what the spirit's unmet innate tiers still lack. That is every subset of `track`, `reclaim`, `site`,
`threat` and `elements`: 32 policies x 37 spirits x 400 seeds.

- `elements` alone against `rules2` (seeds 1-200) is even overall (2,735 better, 2,662 worse), but it is chosen for 23 of
  37 spirits once combined with the others.
- Held-out seeds 201-400: `rules2` 5.28 invader cards, all five extras 5.52, **per-spirit 5.66** (the 16-subset `rules3`
  scored 5.55). Better than `rules2` in 4,345 games, worse in 2,062.

## Newer rules, added one at a time

Rules for prompts that were still random, each tested first as `rules3+rule` against `rules3` (seeds 1-200):

| Rule | What it does | Better / worse | Rounds |
|---|---|---|---|
| `gather` | gather Dahan from safe lands, Invaders from threatened ones | 331 / 351 | same |
| `minor` | always draw minors | 3,019 / 2,742 | +0.02 |
| `major` | always draw majors | 2,533 / 3,101 | -0.06 |
| `pick` | keep the drawn card that helps the innates most; forget the one that helps least | 2,477 / 2,334 | -0.01 |
| **`blight`** | Blight that cascades, or is placed by choice, goes to the land with least Blight, then least own Presence, then fewest Dahan | **1,670 / 692** | **+0.18** |

`gather` is not adopted. The others go through per-spirit greedy tuning: each is added to a spirit's set only if it beats
that set on seeds 1-200.

### Greedy result (now `rules3`)

Per spirit, starting from its 32-subset choice, each of `blight`, `pick`, `minor` and `major` was added if it raised the
mean payoff on seeds 1-200 (`major` and `minor` exclude each other). Adopted: `blight` by 36 spirits, `minor` by 16,
`pick` by 14, `major` by 4.

Held-out seeds 201-400 (37 spirits x 200 games):

| Policy | Invader cards out | Wins | Better / worse than `rules2` |
|---|---|---|---|
| `rules2` | 5.22 | 4 | - |
| 32-subset `rules3` | 5.55 | 8 | |
| **greedy `rules3`** | **5.80** | **15** | **4,998 / 1,688** |

12 of the 15 wins are Eyes Watch from the Trees. Serpent got worse on the held-out seeds (5.37 -> 5.03), so its additions
were noise on the training seeds. The runs found three new engine bugs (Ocean's Drowning on a woven ocean, Weave Together
the Fabric of Place unweaving an empty land, Pact of the Joined Hunt on a spirit with no lands), fixed before adopting.

### Second batch: prompts the player answers for the Invaders

A count of prompts still answered at random (`rules3`, 37 spirits x seeds 401-402, 5,794 decisions) put the order of
resolving Fast/Slow actions first (1,040), then Gather (180), then choices a blight card makes the player take for the
Invaders: where to Build, Add Town/City or upgrade (about 350 together), then Select Power Option (48). Two new extras,
each tested as `rules3+rule` against the tuned `rules3` (seeds 1-200):

| Rule | What it does | Better / worse |
|---|---|---|
| `adverse` | a Build, Add Town/City or upgrade chosen for the Invaders goes to the land it harms least: not about to Ravage, then not about to Build, then without Blight, then fewest Dahan | 224 / 122 |
| `aim` | the spirit's own "Select space to" damage/destroy/remove/Strife goes to the land with most Invaders, as for targeting | 210 / 141 |
| `order` | resolve Gather cards first, then Push/Move, then the rest, Damage/Destroy cards last | 1,683 / 1,768; wins 44 -> 22 |

`adverse` and `aim` are small: the prompts are rare (a blight card's choices come only once the island is blighted). In
greedy tuning 24 spirits took `adverse` and 26 took `aim`, but on held-out seeds 201-400 nothing moved (payoff mean 5.997
-> 6.000, invader cards 5.79 -> 5.80, wins 15 -> 15): the choices were training noise. **Not adopted**; the table is
unchanged. Re-tuned with a stricter gate (a spirit takes a rule only if it is better in significantly more games than
worse, one-sided sign test z > 1.64), with `gather` too: 2 spirits took `gather`, 8 `adverse`, 4 `aim`, and held-out
play still did not move (payoff mean 5.997 -> 5.992, wins 15 -> 14). `order` is worse outright and not adopted (its runs found the Open the Ways loop, now fixed).

### Growth rules

Growth is chosen every round; its rule was crude (reclaim at 1 card, else place presence, else gain a card). Two extras,
as `rules3+rule` against `rules3` (seeds 1-200):

| Rule | What it does | Better / worse | Wins | Rounds |
|---|---|---|---|---|
| `energy` | when the hand has enough cards but too few are affordable this turn, take the growth that gains most Energy | 612 / 377 | 44 -> 43 | +0.03 |
| `cards` | when the hand holds no more cards than the spirit plays a turn, take a growth that gains a Power Card | 1,229 / 1,344 | 44 -> 36 | -0.03 |

`cards` is not adopted. `energy` goes through gated per-spirit tuning.

Gated tuning of `energy`: 5 spirits took it (Ember-Eyed Behemoth, Eyes Watch, Hearth Vigil, Lure, Shadows). Held-out
seeds 201-400: payoff mean 5.997 -> 6.038, wins 15 -> 17, better in 339 games and worse in 161; per spirit Shadows
108 / 10, Behemoth 104 / 58, Hearth 51 / 31, Eyes Watch 72 / 56, Lure 4 / 6. **Adopted** into `rules3`.

**`costly`** (play the most expensive affordable card first; with `elements`, the tie-break) is even overall (1,782 /
1,723, wins 44 -> 33) but strongly spirit-dependent: Lightning +67 net games, Stone's Unyielding Defiance +56, Devouring
Teeth +28; Serpent -44, Sharp Fangs -25. A case for per-spirit tuning.

Gated tuning of `costly`: 6 spirits took it (Devouring Teeth, Finder, Lightning, Stone, Vengeance, Volcano). Held-out
seeds 201-400: payoff mean 6.038 -> 6.067, better 489 / worse 302, wins 17 -> 17. Per spirit: Lightning 104 / 55
(+0.32 rounds), Stone 113 / 57, Devouring Teeth 91 / 59, Vengeance 65 / 30, Volcano 87 / 69, Finder 29 / 32.
**Adopted.**

### Presence from the Energy track (`etrack`)

`etrack`: when placing presence, take it from the Energy track (after `track`'s card-play preference, where a spirit has
both). As `rules3+etrack` against `rules3` (seeds 1-200): **better in 2,180 games, worse in 1,409; wins 49 -> 91; +0.12
rounds** - the largest single gain since `blight`. Eyes Watch 18 -> 51 wins, Grinning Trickster +97 net games, Devouring
Teeth +81, Fathomless Mud +78; Heart of the Wildfire -15, River -13. Gated per-spirit tuning follows.

Gated tuning: 15 spirits took `etrack`, and **every one of them is better on held-out seeds 201-400**: payoff mean
6.067 -> 6.622, wins 17 -> 53, better 1,440 / worse 656. Largest: Grinning Trickster 144 / 49 (+0.69 rounds), Devouring
Teeth 124 / 42 (1 -> 8 wins), Volcano 124 / 58 (+0.69 rounds), Fathomless Mud 112 / 35 (1 -> 9 wins), Eyes Watch 108 /
60 (13 -> 32 wins). **Adopted.** Where a spirit also has `track`, `track` still takes precedence; pruning extras per
spirit (same gate) is next.

### Pruning

Each older extra was then dropped per spirit where that was significantly better on seeds 1-200 (same gate; `prune.py`).
Only 4 removals: Devouring Teeth `major`, Finder `reclaim`, Stone `threat`, Volcano `track`. Held-out: payoff mean
6.622 -> 6.676, wins 53 -> 57 (Devouring Teeth 8 -> 12; the other three even). Adopted, as it passed the gate and
simplifies those profiles. So `track` stays for 33 spirits even next to `etrack`.
