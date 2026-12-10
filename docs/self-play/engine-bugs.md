# Engine bugs found by self-play

Volume random play crashes on engine bugs whether or not that is the aim. Each entry: what is thrown and where, how many games
of the two baseline runs hit it (all 37 spirits, board A, no adversary, seeds 1-200; `random` and `rules`: 14,800 games), and
the seeds that reproduce it (add `--policy rules` for the ones marked so). Fixed bugs are removed from this list and noted in `log.md`.

Reproduce one, printing every decision:

```
dotnet run --project SpiritIsland.SelfPlay -c Release -- --replay --spirit "Finder Of Paths Unseen" --seed 22
```

## Open

| Games | Exception, where | Spirit #seed |
|---|---|---|
| 5 | `ArgumentOutOfRangeException`: countToReplace -1 - `HumanAdjustBinding` ctor via `Space.Humans` (Space.cs:167), from `HearthToken.Foritfy_RemovedPresenceAsync`. A Dahan count on the land is already negative, and stays so (skipping it in that handler only moves the crash); the cause is earlier, near a Ravage that destroys Hearth's last presence there | Hearth Vigil #174; rules: #82 #102 #127 #174 |
| 1 | `InvalidOperationException`: Cannot remove 1 T@2 - `InvaderBinding.ApplyDamageTo1` (InvaderBinding.cs:35) | rules: Hearth Vigil #23 |
| 1 | Not finished after 20,000 decisions (a loop that keeps asking) | rules: Hearth Vigil #46 |

## Rulings made while fixing (for the author to review)

- **Vitality vs. moved Blight** (`VitalityToken`): Vitality now stops only Blight that is *added*, not Blight pushed or gathered in. A move can't have its count changed (the engine threw), and "Vitality: Blight may not be added" reads as about adding. If moved Blight should be stopped too, the move itself has to be refused earlier.
- **Cleaning up Messes is a Drag** now really ignores Let's See What Happens (the card it uses runs in a scope marked `LetsSeeWhatHappens.ScopeKey`), as its text says.
