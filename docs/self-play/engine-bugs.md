# Engine bugs found by self-play

Volume random play crashes on engine bugs whether or not that is the aim. Each entry: what is thrown and where, how many games
of the two baseline runs hit it (all 37 spirits, board A, no adversary, seeds 1-200; `random` and `rules`: 14,800 games), and
the seeds that reproduce it (add `--policy rules` for the ones marked so). Fixed bugs are removed from this list and noted in `log.md`.

Reproduce one, printing every decision:

```
dotnet run --project SpiritIsland.SelfPlay -c Release -- --replay --spirit "Finder Of Paths Unseen" --seed 22
```

## Open

| Games | Exception and where | Spirit #seed (policy) |
|---|---|---|
| 1 | "Restoring the saved game did not end it, but it was saved ended" (`AgentGame.Restore`): a game saved mid-Invader-phase (cursor [2,0]) right after it was lost by "Many Minds is Destroyed" (All Things Weaken destroyed the last presence it saw) replays without the loss: the restored board still has 2 presence and a Many Minds Beast on A6. Either the live presence tally (`SpiritPresenceToken._spaceCounts`, which `IsOnIsland` reads) had drifted from the board, or the save drops something. | Many Minds Move as One #1 (`--openings --payoff powers --opening-rounds 4`, `rules3`) |
| 18 | "'Destroyed Presence => A1' is not an offered option" in rollouts: a restored copy doesn't offer an option the live game did. | Towering Roots #2, #5, #9 ... (`eng:4`) |

Otherwise none. Every crash found so far is fixed (see `log.md`). That covers the `random`, `rules` and `rules2` runs; the `mc` runs
on the 96 benchmark games; and the extras runs (`rules2` with every subset of the extra rules, all 37 spirits, seeds
1-400), and the per-spirit tuning runs (`rules3` with each spirit's candidate profile, seeds 1-400). New ones go here, as a table: games, exception and where, spirit #seed (policy).

## Rulings made while fixing (for the author to review)

- **Vitality vs. moved Blight** (`VitalityToken`): Vitality now stops only Blight that is *added*, not Blight pushed or gathered in. A move can't have its count changed (the engine threw), and "Vitality: Blight may not be added" reads as about adding. If moved Blight should be stopped too, the move itself has to be refused earlier.
- **Cleaning up Messes is a Drag** now really ignores Let's See What Happens (the card it uses runs in a scope marked `LetsSeeWhatHappens.ScopeKey`), as its text says.
- **Hearth: a Dahan that dies when it loses the +4** (`HearthToken`). Destroyed anyway: it is destroyed once, as an ordinary Dahan. Moved or removed out of Hearth's land: it is destroyed on the way out, and nothing arrives. Losing the bonus as it leaves seemed to mean exactly that, but the rules don't say so outright.
- **Blocked Blight** (`BlockBlightToken`, e.g. Infinite Vitality / Entrap the Forces of Corruption): the block now stops only Blight *added*, not Blight gathered or pushed in, as for Vitality.
- **Consider a Harmonious Nature** (Relentless Gaze): "destroy presence instead of adding Blight" now ignores Blight pushed or gathered in, like Vitality.
- **Melt Earth into Quicksand** now destroys only Invaders/Dahan *moved* in, as its text says; it used to destroy pieces built, explored or added there too.
- **Call to Guard** ignores a replaced piece (an Invader losing Strife mid-Ravage), like Keep Watch below.
- **To Dream a Thousand Deaths** (Bringer) now applies only to Bringer's own Powers, as its text says ("When your Powers would Destroy..."). It used to turn *every* "destroy" in the game into Fear and pushes, including fear cards, other effects and blight cards (Ravage damage was not affected). Bringer's results from before 2026-12-10 are affected.
- **Keep Watch for New Incursions** ignores a replaced piece (e.g. an Invader losing Strife mid-Ravage): it was already in the land, not added or moved in.
- **Ocean's Drowning on a woven Ocean** (`Board.Ocean`): when Weave Together the Fabric of Place joins a board's Ocean to a land, that board's "Ocean" is the joined space, so Swallow the Land-Dwellers and the other Drowning effects move pieces into it, and Gather/Sweep into the Sea use it. Reclaimed by the Deeps adds sunk lands' adjacency to it but leaves its outline alone.
- **Open the Ways** (Finder) is offered only if Finder's last resolved action was not Open the Ways ("once between Actions"). It counts only Finder's own actions, so a change made as the last Fast action can't be made again at the start of Slow until Finder acts, though the Invader phase came between.
- **Loyal Guardian** offers to Bring only as many presence as were in the land when the Dahan left. Presence that cannot move (Settle Into Hunting-Grounds) was otherwise offered forever.
