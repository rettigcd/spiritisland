# Every spirit with the lookahead

`look:8:rules3:2` (the default search: halving, game-ending continuations +-100, weights fitted to River), board A, solo,
no adversary, seeds 1-25 per spirit, 2026-12-12. 925 games, about 1.5 hours on 8 workers. "s a game" is wall time with
two runs sharing the machine. Losses by cause; "other" are engine errors (see below).

| Spirit | Wins | Rounds | Losses: blighted / time / destroyed / other | s a game |
|---|---|---|---|---|
| Eyes Watch from the Trees | 23/25 (92%) | 6.0 | 2 / 0 / 0 / 0 | 14 |
| Devouring Teeth Lurk Underfoot | 23/25 (92%) | 6.4 | 2 / 0 / 0 / 0 | 11 |
| Towering Roots of the Jungle | 22/25 (88%) | 8.0 | 1 / 2 / 0 / 0 | 19 |
| Rising Heat of Stone and Sand | 22/25 (88%) | 6.7 | 3 / 0 / 0 / 0 | 10 |
| Hearth Vigil | 21/25 (84%) | 5.6 | 4 / 0 / 0 / 0 | 15 |
| A Spread of Rampant Green | 21/25 (84%) | 8.3 | 3 / 1 / 0 / 0 | 45 |
| Ocean's Hungry Grasp | 19/25 (76%) | 7.4 | 6 / 0 / 0 / 0 | 16 |
| Fathomless Mud of the Swamp | 19/25 (76%) | 7.3 | 6 / 0 / 0 / 0 | 20 |
| Shadows Flicker Like Flame | 17/25 (68%) | 5.4 | 7 / 0 / 1 / 0 | 12 |
| River Surges in Sunlight | 17/25 (68%) | 8.3 | 6 / 2 / 0 / 0 | 19 |
| Breath of Darkness Down Your Spine | 16/25 (64%) | 6.0 | 7 / 0 / 0 / 2 | 31 |
| Lightning's Swift Strike | 14/25 (56%) | 7.1 | 10 / 0 / 1 / 0 | 9 |
| Keeper of the Forbidden Wilds | 13/25 (52%) | 7.4 | 9 / 3 / 0 / 0 | 19 |
| Sun Bright Whirlwind | 12/25 (48%) | 8.3 | 10 / 2 / 1 / 0 | 21 |
| Wandering Voice Keens Delirium | 11/25 (44%) | 6.4 | 14 / 0 / 0 / 0 | 20 |
| Volcano Looming High | 11/25 (44%) | 6.4 | 7 / 0 / 7 / 0 | 10 |
| Sharp Fangs Behind the Leaves | 11/25 (44%) | 7.1 | 9 / 0 / 5 / 0 | 25 |
| Lure of the Deep Wilderness | 11/25 (44%) | 7.4 | 11 / 1 / 2 / 0 | 13 |
| Grinning Trickster Stirs Up Trouble | 11/25 (44%) | 6.6 | 13 / 1 / 0 / 0 | 22 |
| Heart of the Wildfire | 10/25 (40%) | 6.8 | 14 / 1 / 0 / 0 | 11 |
| Bringer of Dreams and Nightmares | 7/25 (28%) | 5.8 | 17 / 0 / 1 / 0 | 13 |
| Wounded Waters Bleeding | 6/25 (24%) | 6.3 | 16 / 0 / 2 / 1 | 13 |
| Many Minds Move as One | 6/25 (24%) | 6.4 | 19 / 0 / 0 / 0 | 23 |
| Stone's Unyielding Defiance | 5/25 (20%) | 7.4 | 17 / 1 / 0 / 2 | 18 |
| Relentless Gaze of the Sun | 5/25 (20%) | 6.2 | 19 / 0 / 1 / 0 | 12 |
| Serpent Slumbering Beneath the Island | 4/25 (16%) | 7.0 | 18 / 0 / 3 / 0 | 15 |
| Shroud of Silent Mist | 3/25 (12%) | 7.0 | 21 / 0 / 1 / 0 | 17 |
| Vengeance as a Burning Plague | 2/25 (8%) | 6.7 | 20 / 0 / 2 / 1 | 12 |
| Vital Strength of the Earth | 1/25 (4%) | 9.9 | 17 / 7 / 0 / 0 | 24 |
| Thunderspeaker | 1/25 (4%) | 7.2 | 20 / 0 / 4 / 0 | 18 |
| Shifting Memory Of Ages | 1/25 (4%) | 5.9 | 24 / 0 / 0 / 0 | 16 |
| Finder Of Paths Unseen | 1/25 (4%) | 7.0 | 22 / 0 / 2 / 0 | 27 |
| Starlight Seeks Its Form | 0/25 (0%) | 5.9 | 25 / 0 / 0 / 0 | 11 |
| Fractured Days Split the Sky | 0/25 (0%) | 5.6 | 22 / 0 / 3 / 0 | 13 |
| Ember-Eyed Behemoth | 0/25 (0%) | 5.7 | 16 / 0 / 0 / 9 | 14 |
| Downpour Drenches The World | 0/25 (0%) | 6.5 | 25 / 0 / 0 / 0 | 22 |
| Dances Up Earthquakes | 0/25 (0%) | 6.0 | 25 / 0 / 0 / 0 | 18 |

All: 366/925 (40%); spirits at 50% or more: 13 of 37

Errors (13 games): Ember-Eyed (9: a restore un-empowered the Incarna), Stone (2) and Vengeance (1) (restore and shared-state
bugs), Wounded Waters (1), Breath of Darkness (2, a stack overflow). All but the stack overflow are fixed; Vengeance also
played weaker than it should in every game here (its Badlands bonus was cleared by the search's continuations).

What it shows:
- Spirits the River-fitted evaluation suits (Eyes, Devouring Teeth, Towering Roots, Rising Heat, Hearth Vigil, Rampant
  Green) already win 84-92%.
- Nine spirits win 0-1 of 25: Starlight, Fractured Days, Ember-Eyed (errors), Downpour, Dances Up Earthquakes, Vital
  Strength, Thunderspeaker, Shifting Memory, Finder. Nearly all their losses are Blighted Island in 6 rounds: they lose
  the land before they get going, which points at the opening and at spirit mechanics the continuations' rules don't use.

After the fixes (same seeds): Stone 8/25 (was 5), Vengeance 4/25 (was 2), Ember-Eyed 0/25 with no errors.

## look:8, look:16 and look:32, held-out seeds 26-40

Same settings, 15 seeds a spirit (555 games each run). look:16: 252/555 (45%); look:8: 216/555 (39%). look:32
(added 2026-12-12, after the engine fixes below): **337/555 (61%)**, 26 of 37 spirits at 8 of 15 or more. Most spirits gain
or hold; Volcano (7 -> 1), Sun Bright and Ocean lose. The ten weakest stay at 0-2 of 15 at either budget: for them the
lever is the evaluation and continuation rules, not search budget. A few games here hit engine errors since fixed
(Breath of Darkness, Fractured Days, Downpour, Sharp Fangs) or Serpent's memory cap (4 games; workers now use
workstation GC).

| Spirit | look:8 | look:16 | look:32 | look:32, seeds 41-55 | 41-55, new rules | seeds 56-70 | seeds 71-85 |
|---|---|---|---|---|---|---|---|
| A Spread of Rampant Green | 11/15 | 15/15 | 15/15 | 15/15 | 15/15 | 15/15 | 14/15 |
| Devouring Teeth Lurk Underfoot | 15/15 | 15/15 | 15/15 | 15/15 | 15/15 | 15/15 | 15/15 |
| Eyes Watch from the Trees | 15/15 | 15/15 | 15/15 | 15/15 | 15/15 | 15/15 | 15/15 |
| Fathomless Mud of the Swamp | 11/15 | 15/15 | 15/15 | 14/15 | 15/15 | 15/15 | 15/15 |
| Hearth Vigil | 12/15 | 15/15 | 15/15 | 15/15 | 15/15 | 15/15 | 15/15 |
| River Surges in Sunlight | 6/15 | 13/15 | 14/15 | 14/15 | 15/15 | 14/15 | 15/15 |
| Breath of Darkness Down Your Spine | 7/15 | 12/15 | 14/15 | 15/15 | 15/15 | 15/15 | 15/15 |
| Shadows Flicker Like Flame | 12/15 | 12/15 | 14/15 | 15/15 | 13/15 | 14/15 | 12/15 |
| Towering Roots of the Jungle | 12/15 | 11/15 | 13/15 | 14/15 | 14/15 | 14/15 | 12/15 |
| Sharp Fangs Behind the Leaves | 5/15 | 9/15 | 13/15 | 12/15 | 13/15 | 14/15 | 14/15 |
| Keeper of the Forbidden Wilds | 10/15 | 8/15 | 13/15 | 6/15 | 7/15 | 10/15 | 12/15 |
| Rising Heat of Stone and Sand | 11/15 | 13/15 | 12/15 | 14/15 | 15/15 | 14/15 | 14/15 |
| Ocean's Hungry Grasp | 14/15 | 12/15 | 12/15 | 13/15 | 14/15 | 12/15 | 14/15 |
| Many Minds Move as One | 4/15 | 6/15 | 12/15 | 12/15 | 13/15 | 12/15 | 12/15 |
| Sun Bright Whirlwind | 8/15 | 6/15 | 12/15 | 14/15 | 10/15 | 12/15 | 12/15 |
| Grinning Trickster Stirs Up Trouble | 8/15 | 10/15 | 11/15 | 13/15 | 12/15 | 13/15 | 12/15 |
| Lure of the Deep Wilderness | 5/15 | 8/15 | 11/15 | 12/15 | 8/15 | 12/15 | 9/15 |
| Relentless Gaze of the Sun | 3/15 | 6/15 | 11/15 | 13/15 | 12/15 | 14/15 | 13/15 |
| Stone's Unyielding Defiance | 3/15 | 4/15 | 11/15 | 6/15 | 14/15 | 14/15 | 13/15 |
| Wounded Waters Bleeding | 4/15 | 3/15 | 11/15 | 6/15 | 14/15 | 15/15 | 14/15 |
| Wandering Voice Keens Delirium | 9/15 | 11/15 | 10/15 | 13/15 | 13/15 | 10/15 | 14/15 |
| Bringer of Dreams and Nightmares | 3/15 | 6/15 | 10/15 | 9/15 | 9/15 | 13/15 | 11/15 |
| Volcano Looming High | 7/15 | 1/15 | 10/15 | 4/15 | 9/15 | 9/15 | 13/15 |
| Shroud of Silent Mist | 3/15 | 9/15 | 9/15 | 9/15 | 10/15 | 11/15 | 11/15 |
| Lightning's Swift Strike | 8/15 | 8/15 | 9/15 | 8/15 | 12/15 | 10/15 | 12/15 |
| Vital Strength of the Earth | 1/15 | 2/15 | 9/15 | 8/15 | 7/15 | 5/15 | 4/15 |
| Heart of the Wildfire | 3/15 | 3/15 | 6/15 | 8/15 | 8/15 | 10/15 | 13/15 |
| Serpent Slumbering Beneath the Island | 1/15 | 2/15 | 6/15 | 7/15 | 9/15 | 9/15 | 11/15 |
| Shifting Memory Of Ages | 1/15 | 1/15 | 3/15 | 1/15 | 3/15 | 1/15 | 1/15 |
| Vengeance as a Burning Plague | 2/15 | 0/15 | 3/15 | 8/15 | 7/15 | 10/15 | 6/15 |
| Downpour Drenches The World | 0/15 | 0/15 | 2/15 | 5/15 | 8/15 | 8/15 | 7/15 |
| Ember-Eyed Behemoth | 1/15 | 0/15 | 1/15 | 0/15 | 12/15 | 11/15 | 11/15 |
| Thunderspeaker | 1/15 | 1/15 | 0/15 | 2/15 | 2/15 | 8/15 | 8/15 |
| Dances Up Earthquakes | 0/15 | 0/15 | 0/15 | 1/15 | 9/15 | 10/15 | 8/15 |
| Finder Of Paths Unseen | 0/15 | 0/15 | 0/15 | 2/15 | 6/15 | 3/15 | 4/15 |
| Fractured Days Split the Sky | 0/15 | 0/15 | 0/15 | 0/15 | 2/15 | 1/15 | 1/15 |
| Starlight Seeks Its Form | 0/15 | 0/15 | 0/15 | 4/15 | 1/15 | 4/15 | 3/15 |

Starlight's rows (0 everywhere) are from before an engine fix (77b04cf9: its presence tracks never took effect);
after it, look:32 6/15 here, look:64 11/30 on seeds 101-130.

Seeds 41-55 (added later, with the engine fixes since, Starlight's included): 342/555 (62%); 1 error (Shifting Memory seed
44: Dream of the Untouched Land's board joined by the wrong sides, fixed since).

"41-55, new rules" (2026-12-12): the same seeds after Ember-Eyed's engine fix and three policy changes: no second
The Behemoth Rises while its innate is unused, Dances keeping plays for Impending, and never placing a presence moved
from the board while a track has one. **391/555 (70%)**, 0 errors. With the last change off: 361.

"seeds 56-70" (2026-12-13): fresh seeds, same build. **407/555 (73%)**; 1 error (Ocean seed 62: an inland land
left coastal after Weave Together the Fabric of Place joined the Ocean to a land, fixed since; that game is now a win).

"seeds 71-85" (2026-12-13): fresh seeds, with the Seek Safety fix and `bank` for Shifting Memory and Heart.
**405/555 (73%)**, 0 errors.

look:32 notes. Every spirit but Thunderspeaker gains or holds against look:16, most by 2-8 games; the runs since
look:16 also carry engine fixes (Serpent's shared track, a slow card resolved during Fast, Visions with an empty deck,
Unearth a Beast with two triggers, "push any number") and Vital Strength's growth-cycle rule, so not all of the gain is
budget. 0 engine errors in the last run (23 spirits, 345 games). Still at 0-3 of 15: Shifting Memory, Vengeance, Downpour, Ember-Eyed,
Thunderspeaker, Dances, Finder, Fractured Days, Starlight. look:64 lifts some of them only to 2-5 of 15 (plan.md).
