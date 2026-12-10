# Engine bugs found by self-play

Volume random play crashes on engine bugs whether or not that is the aim. Each entry: what is thrown and where, how many games
of the two baseline runs hit it (all 37 spirits, board A, no adversary, seeds 1-200; `random` and `rules`: 14,800 games), and
the seeds that reproduce it (add `--policy rules` for the ones marked so). Fixed bugs are removed from this list and noted in `log.md`.

Reproduce one, printing every decision:

```
dotnet run --project SpiritIsland.SelfPlay -c Release -- --replay --spirit "Finder Of Paths Unseen" --seed 22
```

## Open

Every crash from the two baseline runs is fixed (see `log.md`). These are from the `rules2` run (same matrix; add `--policy rules2`):

| Games | Exception, where | Spirit #seed |
|---|---|---|
| 2 | `InvalidOperationException`: Sequence contains no matching element - `TriggerAfterNoRavageOrBuild.AfterInvaderPhase` | Breath of Darkness #2, #26 |
| 1 | Not finished after 20,000 decisions | Breath of Darkness #66 |
| 1 | `InvalidOperationException`: Cannot remove 1 T@2 - `InvaderBinding.ApplyDamageTo1` | Hearth Vigil #23 |
| 1 | `InvalidOperationException`: Cannot remove 1 A7:2D@2,2RHoSaS - `Space.Destroy` (Space.cs:364) | Rising Heat of Stone and Sand #25 |

## Rulings made while fixing (for the author to review)

- **Vitality vs. moved Blight** (`VitalityToken`): Vitality now stops only Blight that is *added*, not Blight pushed or gathered in. A move can't have its count changed (the engine threw), and "Vitality: Blight may not be added" reads as about adding. If moved Blight should be stopped too, the move itself has to be refused earlier.
- **Cleaning up Messes is a Drag** now really ignores Let's See What Happens (the card it uses runs in a scope marked `LetsSeeWhatHappens.ScopeKey`), as its text says.
- **Hearth: a Dahan that dies when it loses the +4** (`HearthToken`). Destroyed anyway: it is destroyed once, as an ordinary Dahan. Moved or removed out of Hearth's land: it is destroyed on the way out, and nothing arrives. Losing the bonus as it leaves seemed to mean exactly that, but the rules don't say so outright.
- **Keep Watch for New Incursions** ignores a replaced piece (e.g. an Invader losing Strife mid-Ravage): it was already in the land, not added or moved in.
- **Loyal Guardian** offers to Bring only as many presence as were in the land when the Dahan left. Presence that cannot move (Settle Into Hunting-Grounds) was otherwise offered forever.
