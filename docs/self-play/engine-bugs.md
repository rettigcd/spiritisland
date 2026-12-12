# Engine bugs found by self-play

Volume random play crashes on engine bugs whether or not that is the aim. Each entry: what is thrown and where, how many games
of the two baseline runs hit it (all 37 spirits, board A, no adversary, seeds 1-200; `random` and `rules`: 14,800 games), and
the seeds that reproduce it (add `--policy rules` for the ones marked so). Fixed bugs are removed from this list and noted in `log.md`.

Reproduce one, printing every decision:

```
dotnet run --project SpiritIsland.SelfPlay -c Release -- --replay --spirit "Finder Of Paths Unseen" --seed 22
```

## Open

None. Every crash found so far is fixed (see `log.md`). That covers the `random`, `rules` and `rules2` runs; the `mc` runs
on the 96 benchmark games; the extras runs (`rules2` with every subset of the extra rules, all 37 spirits, seeds
1-400); the per-spirit tuning runs (`rules3` with each spirit's candidate profile, seeds 1-400); and the lookahead runs
on all 37 spirits (`look:8` and `look:16`, seeds 1-40). New ones go here, as a table: games, exception and where, spirit #seed (policy).
Set `SELFPLAY_STACK=1` to print an error's whole stack.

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
- **Boon of Swarming Bedevilment** now grants Defend for the *target* Spirit's presence, as its text says (it used the caster's). It, Encompassing Ward and Downpour's Rain and Mud now give their Defend at once, in every land: before, a land got it only once a piece next arrived or left there.
- **Loyal Guardian** offers to Bring only as many presence as were in the land when the Dahan left. Presence that cannot move (Settle Into Hunting-Grounds) was otherwise offered forever.
- **A board added by Dream of the Untouched Land** has no spirit of its own (a solo game then has 2 boards and 1 spirit). Effects that act "on each board" for that board's spirit (fear cards such as Overseas Trade Seems Safer) now use the first spirit for it; they used to fail.
- **Terror Stalks the Land** (Breath of Darkness) now abducts a destroyed Invader only when it is itself the only Invader in the land (and not in the Endless Dark). It used to fire on any removal there, including its own abduction, which recursed until the stack overflowed.
- **A piece that arrives already destroyed** (`Move.Apply`), e.g. an Invader abducted with 0 Health because Strife lowered it: the move now ends as a destroy; nothing arrives.
- **Option order after a restore** (`CountDictionary` now keeps insertion order): option lists come out in the order pieces arrived, so a damaged City can now be listed after the undamaged ones. Option text is unchanged.
- **Water Nourishes Life's Growth** (Downpour) asks to destroy a presence for a Blight only if Downpour has a presence in the target land: a range bonus can target a land without one.
- **Peace of the Nighttime Sky** offers its own repeat only while the card is still in play to forget. If Gift of Twinned Days repeats it after it was forgotten, that second resolution can't repeat again.
- **Serpent's shared Earth slot** (`SerpentPresence`, 2026-12-12): the code meant the Earth slot to be shared by both tracks: taken from the Energy track only once 4 Card-play slots are revealed, and revealing it reveals the Card-play track's Earth slot too. A broken comparison made it always on offer and never reveal the Card-play slot; it now does what the code meant. Whether that matches the printed board (can the slot be reached from either track?) is for the author to check. Serpent's results before 2026-12-12 are affected.
