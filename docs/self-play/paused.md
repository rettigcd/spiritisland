# Self-play: paused 2026-12-23, where to pick up

The author paused this effort to go in a different direction. This file says where it stands and what to do next. The plan
is `plan.md`; the past is `log.md`.

## Where it stands

- The bot plays solo games with a lookahead policy (`look:16:rules3:2`, about 16 s a game on 7 workers).
- **Goal 2, openings: done.** `openings.md` has the best first three rounds for all 37 spirits (12-16 seeds each).
  It agrees with the author's written strategies only partly (River round 3 differs; Lightning plays Raging Storm in
  round 1 and takes growth 3 twice, where path 1 does not).
- **Goal 3, spirit reviewer: done.** A new spirit is judged by its win rate against `reviewer-reference.md` (37 spirits,
  10 seeds, 249 wins of 370, 0 errors) plus engine errors. The "too simple" metric was dropped (31-54% across spirits, did
  not separate simple from fiddly ones).
- **Learned-features path: dropped.** Per-land and per-card-play features were built (`LandFeatures.cs`, `EffectTally.cs`,
  `CardReach.cs`, spec in `features.md`) and fitted twice. Agreement with the search rose from 36% to 44-48%, but no win
  rate improved. More search budget is the only lever shown to raise win rate.

## Weakest spirits, and why they lose (loss-cause survey)

Setup: board A, no adversary, `look:16:rules3:2`, seeds 101-130, 30 games each. Author's view: Vital Strength, Downpour and
Shifting Memory "should win more" (Downpour is strong; the other two are not weak).

| Spirit | Wins of 30 | How the losses happen |
|---|---|---|
| Vital Strength of the Earth | 11 | 10 of 19 losses are "Time runs out" at round 10; the rest are blight |
| Downpour Drenches The World | 5 | Blight, 24 of 25 losses, at round 7.7 on average; one game Downpour itself destroyed |
| Shifting Memory Of Ages | 6 | Blight, all 24 losses, at round 6.9 on average |

Reading: Downpour and Shifting Memory die of blight about two rounds before a win would arrive. Vital Strength survives but
does not win fast enough. The cause names in the CSV (many different "Blighted Island-..." cards) are just the card in
play when the blight ran out. Not yet looked at: where the blight comes from in a lost game, or why Vital Strength is slow.

Other low spirits in the reference table: Starlight (2/10), Serpent (2/10), Finder (1/10), Fractured Days (0/10). Finder,
Shifting Memory and Fractured Days are support spirits, which solo play under-rates.

## Next steps, in order

1. **Replay a few lost Downpour and Shifting Memory games** (`--replay`, one setup, one seed) and read where the blight comes
   from and what the player did about it. Then the same for a Vital Strength time-out.
2. **The author's idea (2026-12-23): search the growth and track choices only.** Let the policy choose the land for
   presence and the cards to play; branch only on growth and which track slot presence comes from (about 6 branches a
   round). Go 4-6 rounds deep and record the best choices per spirit. It is a switch on the existing `--openings` search
   (beam search, `--opening-rounds`, `--beam`, `--final`). Time one River line first: 6 choices over 6 rounds is about
   46,000 lines, so it needs a beam. Caution: the best opening varies with the game's seed (River 13/16, Thunderspeaker
   9/16 vs 7/16), so the result is a default, not a script.
3. Then the plan.md items: whole-turn planning search, more search budget on the weakest spirits.

## How to re-run

Build: `dotnet build SpiritIsland.SelfPlay -c Release -o <dir>`. Everything below uses that runner.

- Reference run: `--spirits all --boards A --seeds 1-10 --policy look:16:rules3:2 --out all.csv` (16 minutes).
- Loss survey: `--spirits "Vital Strength of the Earth;Downpour Drenches The World;Shifting Memory Of Ages" --boards A
  --seeds 101-130 --policy look:16:rules3:2 --out s.csv` (5 minutes). Columns `result` and `cause` give the losses.
- Openings: `--openings --policy rules3 --opening-rounds 3 --beam 4 --final 64 --rollouts 16 --seeds 1-12`, then
  `python scripts/openings_table.py <csv>...` (needs only the standard library).
- Replay one game: `--replay` with one spirit, board and seed.

## State of the repo

Branch `self-play`, everything committed. The last commits (reviewer reference, this file) may not be pushed. Never
commit `.mcp.json`, `artwork-cleanup-plan.md`, or the generated `openapi.json` and `types.ts`.
