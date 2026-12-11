# Engine bugs found by self-play

Volume random play crashes on engine bugs whether or not that is the aim. Each entry: what is thrown and where, how many games
of the two baseline runs hit it (all 37 spirits, board A, no adversary, seeds 1-200; `random` and `rules`: 14,800 games), and
the seeds that reproduce it (add `--policy rules` for the ones marked so). Fixed bugs are removed from this list and noted in `log.md`.

Reproduce one, printing every decision:

```
dotnet run --project SpiritIsland.SelfPlay -c Release -- --replay --spirit "Finder Of Paths Unseen" --seed 22
```

## Open

Every crash from the `random`, `rules` and `rules2` runs on seeds 1-200, and from the `mc` runs on the 96 benchmark games, is
fixed (see `log.md`). Below: the crashes from the extras runs (`rules2` with every subset of `track`, `reclaim`, `site`,
`threat`; all 37 spirits; seeds 1-400; 16 x 14,800 games). "Games" counts every policy that hit it, so one seed can count
up to 16 times. Each seed listed reproduces it with the policy given (`--policy`).

| Games | Exception, where | Spirit #seed (policy) |
|---|---|---|
| 14 | Worker passed the memory cap (2 GB) | Relentless Gaze of the Sun #66 (`rules2+track+site+threat`); Relentless Gaze of the Sun #192 (`rules2+reclaim+site+threat`); Relentless Gaze of the Sun #279 (`rules2+reclaim+site+threat`) |
| 13 | InvalidOperationException: Changing Count not allowed for MovedTo. - `AddingTokenArgs.set_Count` (AddingTokenArgs.cs:21) | Relentless Gaze of the Sun #106 (`rules2+track+site+threat`); Relentless Gaze of the Sun #149 (`rules2+track+reclaim+threat`); Relentless Gaze of the Sun #161 (`rules2+threat`) |
| 9 | Exception: somehow we did more damage than we have available - `CombinedDamage.TrackDamageDone` (CombinedDamage.cs:29) | Devouring Teeth Lurk Underfoot #46 (`rules2+reclaim+site`); Shroud of Silent Mist #49 (`rules2+reclaim+site+threat`); Shroud of Silent Mist #309 (`rules2+reclaim+site`) |
| 8 | Not finished after 20000 decisions | Ember-Eyed Behemoth #66 (`rules2+track+site+threat`); Ember-Eyed Behemoth #219 (`rules2+track`); Ember-Eyed Behemoth #293 (`rules2+site+threat`) |
| 8 | ArgumentOutOfRangeException: Removing Count cannot be < 0 (Parameter 'Count') - `Space.SourceAsync` (Space.cs:382) | Lure of the Deep Wilderness #287 (`rules2+reclaim`); Lure of the Deep Wilderness #356 (`rules2`); Thunderspeaker #85 (`rules2+track+site+threat`) |
| 8 | ArgumentException: We don't store dead counts - `Space.ValidateNotDestroyed` (Space.cs:97) | Bringer of Dreams and Nightmares #328 (`rules2+track+reclaim+site+threat`); Bringer of Dreams and Nightmares #337 (`rules2+track+reclaim+site`) |
| 7 | NullReferenceException: Object reference not set to an instance of an object. - `SlowDissolutionOfWillMod.DoReplace` (SlowDissolutionOfWillMod.cs:27) | Fractured Days Split the Sky #144 (`rules2+track+reclaim+site+threat`); Fractured Days Split the Sky #320 (`rules2+reclaim+site+threat`) |
| 6 | NullReferenceException: Object reference not set to an instance of an object. - `Spirit.Target` (Spirit.cs:508) | Towering Roots of the Jungle #202 (`rules2+reclaim+site+threat`) |
| 4 | KeyNotFoundException: The given key 'Endless Dark:1BoDDYS-' was not present in the dictionar - `DistanceFromOceanCalculator.get_Item` (SweepIntoTheSea.cs:70) | Breath of Darkness Down Your Spine #118 (`rules2+site+threat`) |
| 4 | NullReferenceException: Object reference not set to an instance of an object. - `TargetSpaceCtx.Target` (TargetSpaceCtx.cs:32) | Shroud of Silent Mist #270 (`rules2+reclaim+threat`) |
| 3 | ArgumentOutOfRangeException: Specified argument was out of the range of valid values. (Parameter 'c - `Space.AddRemoveStrifeAsync` (Space.cs:253) | Wandering Voice Keens Delirium #80 (`rules2+track+reclaim+threat`); Wandering Voice Keens Delirium #322 (`rules2+reclaim+threat`) |
| 3 | ArgumentOutOfRangeException: Removing Count cannot be < 0 (Parameter 'Count') - `RemovingTokenArgs.set_Count` (RemovingTokenArgs.cs:24) | Shifting Memory Of Ages #234 (`rules2+track+reclaim+threat`); Sun Bright Whirlwind #394 (`rules2+track+reclaim`) |
| 2 | InvalidOperationException: Cannot remove 1 A4:1B,1C@1,2D@6,7HV,1I tokens because there aren't tha - `Space.Destroy` (Space.cs:364) | Hearth Vigil #83 (`rules2+reclaim+site+threat`) |
| 2 | ArgumentOutOfRangeException: countToReplace ('-1') must be a non-negative value. (Parameter 'countT - `Space.AllHumans` (Space.cs:169) | Wandering Voice Keens Delirium #140 (`rules2+track+reclaim+site+threat`) |
| 2 | InvalidOperationException: Sequence contains no matching element - `GameStateSerializationContext.SpaceSpecByLabel` (GameStateSerializationContext.cs:9) | Finder Of Paths Unseen #308 (`rules2+track`) |
| 1 | InvalidOperationException: Cannot remove 1 C@2 tokens because there aren't that many. - `InvaderBinding.ApplyDamageTo1` (InvaderBinding.cs:35) | Thunderspeaker #156 (`rules2+track`) |

## Rulings made while fixing (for the author to review)

- **Vitality vs. moved Blight** (`VitalityToken`): Vitality now stops only Blight that is *added*, not Blight pushed or gathered in. A move can't have its count changed (the engine threw), and "Vitality: Blight may not be added" reads as about adding. If moved Blight should be stopped too, the move itself has to be refused earlier.
- **Cleaning up Messes is a Drag** now really ignores Let's See What Happens (the card it uses runs in a scope marked `LetsSeeWhatHappens.ScopeKey`), as its text says.
- **Hearth: a Dahan that dies when it loses the +4** (`HearthToken`). Destroyed anyway: it is destroyed once, as an ordinary Dahan. Moved or removed out of Hearth's land: it is destroyed on the way out, and nothing arrives. Losing the bonus as it leaves seemed to mean exactly that, but the rules don't say so outright.
- **Keep Watch for New Incursions** ignores a replaced piece (e.g. an Invader losing Strife mid-Ravage): it was already in the land, not added or moved in.
- **Loyal Guardian** offers to Bring only as many presence as were in the land when the Dahan left. Presence that cannot move (Settle Into Hunting-Grounds) was otherwise offered forever.
