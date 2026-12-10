# Engine bugs found by self-play

Volume random play crashes on engine bugs whether or not that is the aim. Each entry: what is thrown and where, how many games
of the baseline run hit it (all 37 spirits, board A, no adversary, seeds 1-200, random policy: 7,400 games), and the seeds that
reproduce it. Fixed bugs are removed from this list and noted in `log.md`.

Reproduce one, printing every decision:

```
dotnet run --project SpiritIsland.SelfPlay -c Release -- --replay --spirit "Finder Of Paths Unseen" --seed 22
```

## Open

| Games | Exception, where | Spirit #seed (examples) |
|---|---|---|
| 19 | `ArgumentOutOfRangeException`: Quota group must have at least 1 class - `Quota.AddGroup` / `Quota.VerifyClasses` (Quota.cs:34, :53) | Finder Of Paths Unseen #22 #26 #29 #33 #69 #78 #89 #92 |
| 8 | `NullReferenceException` - `APallUponTheLand.Destroy1PresenceOnBoard` (BranchAndClaw, APallUponTheLand.cs:33) | Ocean's Hungry Grasp #80 #101 #104 #163 #169 #175 |
| 4 | `InvalidCastException`: BlightToken to HumanToken - `ITokenExtensions.AsHuman` (IToken.cs:19) | Grinning Trickster #77, Shroud of Silent Mist #85, Stone's Unyielding Defiance #73, Towering Roots #161 |
| 2 | `CardNotAvailableException` - `Spirit.PlayCard` (Spirit.cs:611) | Bringer of Dreams and Nightmares #153 #197 |
| 2 | `ArgumentException`: We don't store dead counts - `Space.SinkAsync` (Space.cs:320) | Ember-Eyed Behemoth #157, Rising Heat of Stone and Sand #19 |
| 2 | `InvalidOperationException`: Sequence contains no elements - `DryWoodExplodesInSmolderingSplinters.ActAsync` (line 15) | Grinning Trickster #56 #57 |
| 1 | `NullReferenceException` - `Cmd.DestroyPresence` (Cmd.cs:203) | Breath of Darkness Down Your Spine #62 |
| 1 | `InvalidOperationException`: Pending decision was not properly awaited (after "Cleaning up Messes is a Drag" destroy presence for blight cleanup) | Grinning Trickster #199 |
| 1 | `ArgumentOutOfRangeException`: countToReplace -1 - `Space.Humans` (Space.cs:167) | Hearth Vigil #174 |
| 1 | `InvalidOperationException`: adding MM-Beast reason Added - `ManyMindsBeast.HandleTokenAddedAsync` (AJoiningOfSwarmsAndFlocks.cs:77) | Many Minds Move as One #127 |
| 1 | `Exception`: Growth Through Sacrifice appears multiple times - `A.PowerCard` constructor (PowerCard.cs:17) | Stone's Unyielding Defiance #138 |
| 1 | `InvalidOperationException`: Changing Count not allowed for MovedTo - `AddingTokenArgs.set_Count` (AddingTokenArgs.cs:21) | Towering Roots of the Jungle #82 |
