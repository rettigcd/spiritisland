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
| 2 | InvalidOperationException: Sequence contains no matching element - `GameStateSerializationContext.SpaceSpecByLabel` (GameStateSerializationContext.cs:9) | Finder Of Paths Unseen #308 (`rules2+track`) |

Diagnosis of the last one (Finder #308, `rules2`, both with and without `track`): Weave Together the Fabric of Place
merged A5, one end of Finder's gateway, into a woven land. `GatewayToken` keeps its ends as `SpaceSpec`s and saves them
by label, but "A5" no longer exists while the land is woven, so saving the checkpoint throws. The gateway's own linking
(`GetLinked` compares `SpaceSpec`s) is also stale while woven. A proper fix makes the gateway resolve an end through the
woven land that contains it, and makes saving and restoring find a woven land's original lands. Not done yet: 2 games in
about 240,000.

## Rulings made while fixing (for the author to review)

- **Vitality vs. moved Blight** (`VitalityToken`): Vitality now stops only Blight that is *added*, not Blight pushed or gathered in. A move can't have its count changed (the engine threw), and "Vitality: Blight may not be added" reads as about adding. If moved Blight should be stopped too, the move itself has to be refused earlier.
- **Cleaning up Messes is a Drag** now really ignores Let's See What Happens (the card it uses runs in a scope marked `LetsSeeWhatHappens.ScopeKey`), as its text says.
- **Hearth: a Dahan that dies when it loses the +4** (`HearthToken`). Destroyed anyway: it is destroyed once, as an ordinary Dahan. Moved or removed out of Hearth's land: it is destroyed on the way out, and nothing arrives. Losing the bonus as it leaves seemed to mean exactly that, but the rules don't say so outright.
- **Consider a Harmonious Nature** (Relentless Gaze): "destroy presence instead of adding Blight" now ignores Blight pushed or gathered in, like Vitality.
- **Melt Earth into Quicksand** now destroys only Invaders/Dahan *moved* in, as its text says; it used to destroy pieces built, explored or added there too.
- **Call to Guard** ignores a replaced piece (an Invader losing Strife mid-Ravage), like Keep Watch below.
- **To Dream a Thousand Deaths** (Bringer) now applies only to Bringer's own Powers, as its text says ("When your Powers would Destroy..."). It used to turn *every* "destroy" in the game into Fear and pushes, including fear cards, other effects and blight cards (Ravage damage was not affected). Bringer's results from before 2026-12-10 are affected.
- **Keep Watch for New Incursions** ignores a replaced piece (e.g. an Invader losing Strife mid-Ravage): it was already in the land, not added or moved in.
- **Loyal Guardian** offers to Bring only as many presence as were in the land when the Dahan left. Presence that cannot move (Settle Into Hunting-Grounds) was otherwise offered forever.
