# Engine bugs found by self-play

Volume random play crashes on engine bugs whether or not that is the aim. Each entry: what is thrown and where, how many games
of the two baseline runs hit it (all 37 spirits, board A, no adversary, seeds 1-200; `random` and `rules`: 14,800 games), and
the seeds that reproduce it (add `--policy rules` for the ones marked so). Fixed bugs are removed from this list and noted in `log.md`.

Reproduce one, printing every decision:

```
dotnet run --project SpiritIsland.SelfPlay -c Release -- --replay --spirit "Finder Of Paths Unseen" --seed 22
```

## Open

None. Every crash from the `random`, `rules` and `rules2` runs, and from the `mc` runs on the 96 benchmark games, is fixed (see `log.md`). New ones from later runs go here.

| Games | Exception, where | Spirit #seed |
|---|---|---|

## Rulings made while fixing (for the author to review)

- **Vitality vs. moved Blight** (`VitalityToken`): Vitality now stops only Blight that is *added*, not Blight pushed or gathered in. A move can't have its count changed (the engine threw), and "Vitality: Blight may not be added" reads as about adding. If moved Blight should be stopped too, the move itself has to be refused earlier.
- **Cleaning up Messes is a Drag** now really ignores Let's See What Happens (the card it uses runs in a scope marked `LetsSeeWhatHappens.ScopeKey`), as its text says.
- **Hearth: a Dahan that dies when it loses the +4** (`HearthToken`). Destroyed anyway: it is destroyed once, as an ordinary Dahan. Moved or removed out of Hearth's land: it is destroyed on the way out, and nothing arrives. Losing the bonus as it leaves seemed to mean exactly that, but the rules don't say so outright.
- **Keep Watch for New Incursions** ignores a replaced piece (e.g. an Invader losing Strife mid-Ravage): it was already in the land, not added or moved in.
- **Loyal Guardian** offers to Bring only as many presence as were in the land when the Dahan left. Presence that cannot move (Settle Into Hunting-Grounds) was otherwise offered forever.
