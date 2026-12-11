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
