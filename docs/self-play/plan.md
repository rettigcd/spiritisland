# Plan: a self-play runner and an agent that plays solo

## How to use this plan and its log

Two files in this folder: `plan.md` (this file) and `log.md`.

- **The plan is the present and the future.** It never lists finished work.
- **The log is the past.** Append-only; each entry is a `## YYYY-MM-DD HH:MM` heading and a short description.

## Goal

Three outcomes the author wants:

1. **A seat-filler.** An agent that can hold one seat in a multiplayer game, so play continues when a player steps away.
2. **An opening analyst.** A strong agent that can find the best opening for each spirit (they all differ).
3. **A spirit reviewer.** An agent that can judge a new spirit: too strong, too weak, or too simple (no real choices).

## Direction (author's decision)

**Do all of it solo first.** A strong solo player should be a reasonably strong multiplayer one, and solo scope removes the two
things that made goal 1 awkward: no teammates to model inside rollouts, and no other spirit's hidden hand to peek at. Goals 2 and 3
are natively solo anyway - a spirit's opening and its balance are normally judged solo. The multiplayer integration for goal 1 is
deferred to the end.

Solo scope also means no harness work up front: `AgentGame` is already single-spirit, so the runner can go on top of what is in the
repo today.

## Current focus (author, 2026-12-11): one spirit at a time, to a winning player

**River Surges in Sunlight first; if River gets there, Lightning's Swift Strike next.** The target is winning more than
half of solo games (no adversary, board A). Whole-population tuning (steps 6-9) improved results across spirits but left
almost every spirit losing; reaching 50% needs the losses diagnosed one by one, which is practical for one spirit and lets
the author judge the play. Method:

- Measure: win rate and the cause of each loss, `River`, board A, no adversary, a fixed seed set (tune on 1-200, check on
  201-400), the best available policy (`rules3`, `eng:4`).
- Replay losses, classify why (which land blighted out, which Ravage went unanswered, short of powers or of planning),
  fix the commonest cause (a rule, a River-specific heuristic from the author's strategy text, or an engine bug), repeat.
- Keep the all-spirit `rules3` run as a regression check, and log each change with its effect on the win rate.
- What generalizes (reading the Invader cards ahead, defending the land about to Ravage) goes into the shared rules.

Where it stands: the lookahead (`look`, `LookaheadPolicy`) with evaluation weights fitted to its own games
(`SELFPLAY_FEATURES` + `scripts/fit_eval.py`; now the defaults) is the policy. `look:8:rules3:2` (two Invader phases ahead).
Defaults since 2026-12-11/12: a game-ending continuation scores +-100 (was 1000) and sequential halving spends the
rollouts (was flat); the tables below were measured before those unless they say so. Each helped on every spirit tried
(River, Lightning, Sun Bright); Lightning now gets look:32's strength at look:16.

| Spirit | rules3 | look:8:rules3:2 | look:16:rules3:2 | look:32:rules3:2 |
|---|---|---|---|---|
| River Surges in Sunlight | 0% | ~45% (400 seeds) | 63% (101-400), 60% (1-100); with halving 76% (101-300) | with halving **86%** (101-200; look:16 80% there) |
| Lightning's Swift Strike | 0.5% | ~41% (400 seeds) | 49% (1-100); with halving 61% (101-300), 63% (1-100) | 62% (101-400), 60% (1-100); with halving **70%** (101-300; look:16 61% there) |
| Eyes Watch from the Trees | 21% | **92%** (101-300), 97% (1-100) | - | - |

The goal for this focus (River, Lightning and one more above 50%) is met.

**Next target (author, 2026-12-11): the remaining low-complexity spirits above 50%, one at a time:** Shadows Flicker Like
Flame, Vital Strength of the Earth, then the Horizons spirits (Devouring Teeth Lurk Underfoot, Fathomless Mud of the Swamp,
Rising Heat of Stone and Sand, Sun Bright Whirlwind). For each: look:8 on seeds 1-100; if short, more rollouts, then
diagnose losses; confirm on held-out seeds 101-300.

| Spirit | look:8:rules3:2 (1-100) | best setting | held-out |
|---|---|---|---|
| Shadows Flicker Like Flame | 74% | look:8:rules3:2 | **71%** (101-300) |
| Vital Strength of the Earth | 8% | its extras + weights, growth by the author's cycle rule (default now); look:64: 68% (34/50) | **64%** (51-150; look:32 50%, look:16 38%, look:8 18%) |
| Devouring Teeth Lurk Underfoot | 89% | look:8:rules3:2 | **96%** (104/108 of 101-300) |
| Fathomless Mud of the Swamp | 88% (38/43) | look:8:rules3:2 | **82%** (101-300) |
| Rising Heat of Stone and Sand | 67% | look:8:rules3:2 | **69%** (101-300) |
| Sun Bright Whirlwind | 40% | look:16:rules3:2, terminal 100 (70%) | 62% (101-300); with halving **64%** |

The low-complexity list is done (all above 50% held out). **Since then (2026-12-12): every spirit at look:32** (seeds
26-40, all-spirits.md): 337/555 (61%; look:16 45%), 26 of 37 spirits at 8 of 15 or more. **The weakest spirits at more
search.** Several "weak" spirits only needed budget: at look:32, seeds 101-130, Volcano 60%, Wounded Waters 57%, Heart
of the Wildfire 53%, Stone 50% (all 1-4 of 15 at look:16). Still at 0-3 of 15 at look:32 (seeds 26-40): Vengeance,
Shifting Memory, Downpour, Serpent (memory cap), Ember-Eyed, Thunderspeaker, Dances, Finder, Fractured Days, Starlight.
At look:64 (26-40): Serpent, once three engine bugs were fixed, about half (23/45 with 101-130); Downpour, Vengeance
5/15, Finder 4, Thunderspeaker, Dances, Fractured Days, Shifting Memory 2, Starlight, Ember-Eyed 0. For those: a
plan-level rule per spirit, as Vital Strength's growth cycle (best from an expert's game). At look:128 (26-40): Vengeance 7/15,
Downpour 6, Shifting Memory 5, Thunderspeaker and Ember-Eyed 3, Dances and Finder 2, Fractured Days 0. Starlight's 0
everywhere was an engine bug (its tracks never took effect, fixed 77b04cf9): now 37% at look:64 (101-130). Per-spirit
weight tuning at look:8 was noise for these (log).

**Method from here (agreed with the author 2026-12-11): expert iteration.** Search plays; learned parts copy and guide it;
repeat. Playing = guided search (lookahead with a learned evaluation, later a learned policy for continuations and as a
fast player without search). Learning = fit the evaluation (and later the policy) to the search's own games. Card and
spirit properties as inputs, not names, so it carries to spirits it hasn't seen (the reviewer goal). Neural networks
would be the learned parts, not a replacement; genetic algorithms only for a few hyperparameters. Steps:
1. Evaluation: non-linear models tie the linear one on today's ~25 whole-board totals (log, 2026-12-11), so first
   position-aware inputs. Records now carry a per-land snapshot (SELFPLAY_FEATURES); design features offline on them.
2. A learned continuation policy (copy the search's choices), replacing rules3 inside rollouts; then a fast player.
3. Cheaper search: sequential halving is now the default (as strong at half the rollouts); continuations keep no
   checkpoints and no alerts, and no longer idle 20 ms when they end the game (River look:8 seed 5: 42.7 s -> 12.5 s, same
   decisions). The machine has 8 physical cores: 8 workers run a batch as fast as 16, so two 8-worker runs can share it.
   The engine profile is now flat (no method over ~4%). Next: shorter continuations once the evaluation is good.
4. Expert review: the author may annotate losses (Vital Strength first); annotated decisions become test positions.

Vital Strength is parked at 20%: spirits/vital-strength.md has the study and every attempt. More search makes it
worse, so its evaluation is what is wrong; an expert's notes on its losses are the most promising next step. Three
losses are written out for annotation in `reviews/` (README there says how to mark them up).

Open:
- The all-spirit picture is in `all-spirits.md` (look:8, 25 seeds each): 40% overall, 13 of 37 spirits at 50% or more,
  nine at 0-1 of 25; look:16 on held-out seeds 26-40: 45%. The low ones, one at a time: Thunderspeaker parked
  (spirits/thunderspeaker.md: 14 variants, all 1-4 of 25). Downpour had an engine bug (Pour Down Power offered in Growth),
  fixed, still 0-2 of 25. Replays of Starlight (banks $7 it never spends) and Dances (makes $0 cards Impending) show
  plans the continuations don't have, not broken rules. For these, weight and rule tweaks don't move the result:
  next is a learned continuation policy (step 2) or an expert's notes on a loss (step 4).
- Evaluation fitted to the search's own values (scripts/fit_values.py): worse than the defaults overall, better for
  Wounded Waters only, which now uses it (`LookaheadPolicy.SpiritWeights`, the place for any spirit's own weights).
- Cost: not searching decisions where the rules are already good (damage assignment).
- Tried and worse: a three-phase horizon (22/100), refitting a third time (37/100), inner rules3+reach (32/100),
  a Lightning-only fit (33/100 against 42).
- Harder settings once the author wants them: adversaries, other boards.

## What the repo already has (checked 2026-12-10)

- **`SpiritIsland.Mcp/Agent/AgentGame.cs`** - the headless harness. Single spirit only (`GameState.Spirits.Single()` at lines 178
  and 236; `NewGameRequest` takes one `Spirit`). Needs no change while the work stays solo.
- **The decision seam:** `GetDecision()` returns a `DecisionSnapshot` (`Prompt`, `Options`, `Version`); `Select(version,
  optionText)` answers it. A policy is a function from one `DecisionSnapshot` to one of its option strings, and nothing more.
- **`AutoSelectSingleOption`** (line 125) defaults to true: a decision with one option is answered by the engine and never reaches
  the policy. So the decisions a policy is *asked* about are the real choices - this is what makes the "too simple" metric
  well-defined.
- **`RandomAgent.Play(game, agentSeed)`** - the baseline policy, and the rollout policy a search would use. The game seed and the
  agent seed are separate, so an A/B of two policies can hold the shuffles fixed and compare on identical games.
- **`GameCopy.cs`** - cloneable state, which is what search needs and is usually the expensive retrofit. `Save()`/`Restore()`
  (lines 46 and 64) persist a game as JSON.
- **`InvaderPhasePrediction.cs`** - a forward model of this round's Ravage, Build and Explore per land.
- **`GameOverLogEntry`** (`SpiritIsland/Core/GameOverLogEntry.cs`) - `Result` (win/loss) and `Cause` (which condition fired).
- **Replays are deterministic**, and tested: `SameSeedAndChoices_ReproduceSameGame` in `SpiritIsland.Tests/Mcp/AgentGame_Tests.cs`.
  A crash in a volume run therefore reduces to a (game seed, agent seed) pair that reproduces in the debugger.
- **`GameScore`** (`SpiritIsland/Core/GameScore.cs`) - the official optional score and its parts, computed from a `GameState`.
  In the engine, not the runner, so the web and desktop game-over screens can show it too (not wired up there yet).
- **The self-play runner, `SpiritIsland.SelfPlay`** (console app, references `SpiritIsland.Mcp` for `AgentGame`). Usage:
  `dotnet run --project SpiritIsland.SelfPlay -c Release -- --help`. A matrix of `--spirits` x `--boards` x `--adversaries`
  (e.g. `none;England:0-2`) x `--seeds 1-500`, one CSV row per game, a five-line summary per setup on the console. `--replay`
  plays one seed with every decision printed. `--list` names the spirits, boards and adversaries. Tests:
  `SpiritIsland.Tests/SelfPlay/SelfPlay_Tests.cs`.
  - **Policy seam:** `IPolicy.Choose(game, decision)` returns one option string; `Policies.Create(name, agentSeed)` makes one per
    game. Three exist (`SpiritIsland.SelfPlay/Policies.cs`):
    - `random` - same choices as `RandomAgent` for the same seed.
    - `rules` (`RulesPolicy.cs`) - never "Done" while something else is offered; growth reclaims at 1 card, else places
      presence; a power's land is the one with the most invaders; damage goes to the invader closest to dying; else random.
    - `rules2` - `rules` plus the face-up invader cards: a land's invaders count x3 where the Ravage card matches it and +2
      where the Build card does; pushes move invaders out of those lands. Beats `rules` on the same games (2,337 better,
      1,271 worse of 7,400; rounds 4.08 -> 4.24).
    - `mc:<n>[:rules]` (`Search.cs`) - flat Monte Carlo: n rollouts per option, each restoring the game from `AgentGame.Save()`
      in its own task, reshuffling the unseen cards (`Determinize.Reshuffle`: invader cards within stage, both power decks,
      unearned fear cards - the decks' `ShuffleUnrevealed`/`ShuffleUnseen`/`ShuffleUnearned`, for search only), then playing
      to the end randomly (or by `rules`). Picks the best mean `Payoff.Of`. Records the step 3 columns.
  - **The agent seed is the game seed** (`GameRunner.AgentSeedFor`), so a CSV row's `gameSeed` alone reproduces the game.
  - **Worker processes:** games run in `--threads` child processes (the runner started with `--worker`), one game at a time each,
    jobs and results as JSON lines over stdin/stdout. An engine bug that kills the process (a stack overflow cannot be caught in
    .NET) costs one game, recorded as `Crash` with the first frames of our code from its stderr, and the worker is replaced. A
    game past `--timeout` (default 300 s) is killed with its process and recorded as `Timeout`. `--in-process` runs games as
    tasks in one process instead (an engine crash then ends the run). More than 20,000 decisions is an `Error`. Engine
    exceptions are caught from the game log (`ExceptionEntry`) into the `error` column, unwrapped, with the first frame in our code.
- **`engine-bugs.md`** (this folder) - the engine bugs volume play has hit, with seeds that reproduce each.
  - **Columns:** seeds, policy, setup, difficulty, result (`Victory`/`Defeat`/`Error`/`Timeout`), cause, official score and its
    parts, fear cards earned, fear in the pool, terror level, rounds, decisions asked, options offered (summed, so options per
    decision is the mean branching factor), ms, error.
  - **Building while the MCP server runs:** it locks `SpiritIsland.Mcp/bin`, so build with `-o <elsewhere>`.

## Design (author's decisions)

- **The policy and the runner stay separate.** The runner owns the seed loop and the bookkeeping; the policy only answers
  decisions. One policy then serves both the volume runs and, later, a live seat - there is never a second decision-maker to keep
  in step.
- **Output discipline: one row per game to a file, aggregates only to the console.** Per-decision logs pulled into an agent's
  context are the one real token cost in this work, and they are avoidable. Replay a single seed verbosely when diagnosing.
- **Determinization.** A search policy must reshuffle what the spirit has not seen (invader deck, power decks, face-down fear
  cards) at the start of each rollout. Without it the search exploits the deck order it peeked at, which would silently corrupt
  the openings table - it would report clairvoyant lines as good openings. Build it in from the start rather than retrofitting it
  once the numbers look too good.
- **Random play never wins (author's call), so the payoff is "how close it came", not win/loss.** A binary payoff would score every
  option 0 and rank nothing, and easing the difficulty cannot rescue it: random play loses even with no adversary. The payoff is
  shaped from the final state from the start.
- **The reported score is the game's official optional score** (Rules Reference v1.2, "Scoring (Optional)", rulebook p23; also
  `docs/rules.md`). X is the number of players (1 while solo):
  - Victory: 5 x Difficulty, +10 for winning, +2 per Invader Card remaining in the deck, +1 per X living Dahan, -1 per X Blight on
    the island.
  - Defeat: 2 x Difficulty, +1 per Invader Card not in the deck (discard plus the face-up cards under Invader Actions), +1 per X
    living Dahan, -1 per X Blight on the island.

  The runner reports this score (`GameScore`), unaltered, as the headline number. Difficulty is `AdversaryLevel.Difficulty`, and
  it only matters across setups: within one setup it adds the same constant to every game.
- **But the search does not use the official score as its payoff for a loss (decided 2026-12-10, from the baseline data -
  author to review).** The expectation was that its +1 per invader card drawn made it "how long it took to lose". Under random
  play it is the reverse: a round survived adds 1 but costs more than 1 in Dahan killed and Blight added, so the average score
  falls from 6.5 for a loss in round 1 to 0.6 for one in round 5, and the highest-scoring spirits are the ones most often
  destroyed in round 2 or 3. A search guided by it would learn to lose fast. The search's payoff (`Payoff.Of`) is therefore
  ordered, with weights wide enough that each term only breaks ties in the one before:
  1. a win beats any loss (wins rank among themselves by the official score, which rewards winning fast);
  2. invader cards drawn - time survived, the author's original "how long it took to lose";
  3. fear cards earned - progress toward a fear victory, which the official score ignores;
  4. living Dahan minus Blight on the island - the official score's own tie-breakers.

  The weights are provisional; revisit them once a policy wins at all.
- **The search's internal payoff and the reported metric are separate.** The runner reports the official score and each of its
  parts (win rate, invader cards drawn, Dahan, Blight) plus fear earned as separate columns, so the payoff's choices cannot
  contaminate the goal 2 and goal 3 numbers. Win rate becomes the headline once a policy wins at all; until then compare
  policies on rounds survived first and official score second - the official score alone would rank a policy that loses fast
  above one that holds out.
- Only as a last resort hand-write a mid-game state evaluator with truncated rollouts, which is the point where the method stops
  being domain-free.
- **The rule-based policy is a baseline, not a project.** It exists to give the search a fairer yardstick than random; no more
  rules get added unless the search needs a better rollout policy.
- **Start flat, not tree.** Flat Monte Carlo - try each option N times with random rollouts, take the best - is about a dozen
  lines on top of `RandomAgent` and already gives a real strength number against the baseline. Add the UCT tree only if the flat
  version earns it; games here run dozens of decisions deep, so a tree may go thin fast.
- **Once a tree exists, play the most-visited option, not the best average.** A small sample that got lucky outranks a large
  honest one otherwise.

## Next steps

Steps keep their numbers as they finish, so the log's references to them stay valid. Done: 1 (the runner), 2 (both baselines:
`baseline-random.md`, and `rules` in `log.md`).

3. **On hold (author, 2026-12-10): the "too simple" metric.** The author's priority is a policy that plays a spirit well; this waits. **The "too simple" metric - run it and read it.** Built into the search: the `searched`, `mattered` and `meanSpread` columns
   (decisions with a real choice; how many had a best option clearly better than the worst; best minus worst in rounds).
   Remaining: run `mc` over all spirits (about 100 s a game, so e.g. 37 spirits x 16 seeds is about an hour on 16 cores), and
   check the measure means something: it should rank spirits known to be simple (e.g. River) below ones known to be fiddly.
   The noise threshold (twice the standard error) may need tuning once real numbers are in.
4. **Priority (author, 2026-12-10): make the policy play well.** **Make the search stronger, then decide on UCT.** Measured (`search-flat-mc.md`): `mc:10` beats random in 96 of 96 games;
   rules rollouts (`mc:10:rules`) beat `mc:10` in 72 of 96 and **win 5** (Lightning 4, Vital Strength 1); successive halving
   (`sh:10`) gains nothing at this budget. Decision: **`mc:<n>:rules` is the search to build on.** Remaining, in order:
   - More rollouts (`mc:20:rules`) on the same 96 games: is strength still rising with budget? (Running.)
   - Better rollouts are the lever that paid. `rules2` (threat-aware) is better on its own; next, `mc:10:rules2` on the same
     96 games against `mc:10:rules`. If it pays, further rollout rules (growth by the spirit's energy/card needs, card choice
     by elements for innates) follow the same test: better alone first, then better as rollouts.
   - UCT only if more rollouts stop paying.
   - **Per-spirit play (author, 2026-12-10: "each spirit has their own strengths").** Layer 1 done: four switchable extra
     rules, tuned per spirit by self-play into **`rules3`** (`SpiritProfiles.cs`, `rules-extras.md`). Now eleven extras
     in use (`track`, `reclaim`, `site`, `threat`, `elements`, `blight`, `pick`, `minor`, `major`, `energy`, `costly`);
     on held-out seeds the current table scores a payoff mean of 6.07 against `rules2`'s 5.28 (invader cards 5.22 ->
     about 5.8; wins 4 -> 17). With the first, four-extra table as rollouts it paid too: **`mc:10:rules3` wins 10 of 96** (3 for `mc:10:rules2`), 8.05 rounds against 7.77
     (`search-flat-mc.md`). **`mc:<n>:rules3` is now the search to build on.** Use `--timeout 1800` for it: games run longer.
     **How a new rule is added** (decided 2026-12-10): write it as an extra; test it as `rules3+rule` against `rules3` on
     seeds 1-200 (a minute); then tune per spirit. Step 1 is every subset of the core extras (`track`, `reclaim`, `site`,
     `threat`, `elements`; 32 runs per seed range). Step 2 adds the newer rules (`blight`, `pick`, `minor`/`major`) one at a
     time, kept for a spirit only if it beats that spirit's current set on seeds 1-200 in
     significantly more games than it loses (sign test z > 1.64; `tune5.py`; adopting on the mean alone took noise). Then check on seeds 201-400
     (`tune2.py`/`tune3.py` in the scratchpad; `SELFPLAY_PROFILES` tries a profile without a rebuild). Rules tried and not
     adopted: `gather`, `adverse`, `aim`, `order`, `cards` (`rules-extras.md`). What paid lately: rules for
     frequent decisions (growth, which card to play), tuned per spirit with the gate. Remaining:
     - Done: `mc:10:rules3` with the new table on the 96 games: 11 wins (10 before), 8.25 rounds (8.04), better in 55,
       worse in 40 (`search-flat-mc.md`). Rollout quality still pays. More budget does not: `mc:20:rules3` survives 0.6
       rounds longer but wins 10 against 11 and is even by payoff. **Decision: no UCT for now; improve the rules.**
     - More rules for prompts still answered at random. Counted (2026-12-10): resolve order (1,040 of 5,794 decisions;
       a text-based order lost), Gather (180), Select Power Option (48), presence moves, which card to reclaim. The
       land-choice rules for rare prompts (`adverse`, `aim`) measured nothing on held-out seeds, so the next rule should
       target a frequent prompt or be spirit-specific (layer 2).
     - Layer 2: hand-written rules for one spirit (e.g. River's Bounty gathers Dahan into a land about to Ravage), each
       kept only if it beats `rules3` for that spirit on held-out seeds. Sources: the author's strategies and what the
       openings search finds.
5. **Openings table** per spirit. Built: `--openings` (`Openings.cs`). Round 1 alone has about 7 x 18 x 32 x 15 lines for
   River, so instead of enumerating them it **beam-searches** the opening decisions (growth, presence placement, cards played
   in round 1). Each option is scored by `--rollouts` rollouts (unseen cards reshuffled); the best `--beam` lines go on, and the
   rest of the game, including everything between opening decisions, is played by `--policy` (the downstream policy, held
   fixed). Finalists, plus the policy's own opening as a yardstick, are then re-scored with `--final` fresh rollouts, because
   the best of many noisy scores is biased upward. Per spirit it prints each seed's best line with the land taken out
   ("2 energy => A4" is "2 energy"), how much it beats the yardstick by, and which growth choices recur. Remaining:
   - First result: `openings-river.md`. The search agrees with the author's River strategy on the card-play track and
     mostly on growth, but only the author's line ever won (5 of 1,024 rollouts). **Next: make the search see wins** -
     the payoff ranks survival first and 8 rollouts rarely contain a 0.5% win. Options: a payoff term for win progress
     (fear toward the next Terror Level, invaders destroyed), more rollouts for the finalists' parent decisions, or a
     win-only re-scoring of the final beam with many rollouts. Test each by whether the free search then finds the
     author's line (or one that wins as often). Tried: 32 rollouts per option makes the search converge on the author's
     rounds 1-2 (12 of 16 seeds) and score as well; `--payoff progress` changes little. Wins stay too rare to rank lines,
     so **openings are ranked by survival, with 32 rollouts per option** (`openings-river.md`). Open: round 3 (search
     reclaims, author grows) - test whether a downstream policy that reclaims earlier changes it.
   - Then run it over all spirits (a few seeds each).
   - Check the result against what the author knows (`strategies/Lightning.txt`, `strategies/thunderspeaker.txt`,
     `strategies/River.txt`). Decision (2026-12-10, with the author): these strategies are a **check and a competitor, never
     an input**. The search must find an opening on its own; the author's opening can be added as one more finalist, scored
     with the same fresh rollouts. Building a strategy into a spirit's rollout policy would make that spirit's numbers
     incomparable with the others' (goal 3) and echo the strategy back as a result (goal 2); it is allowed only for goal 1's
     seat-filler, where playing well is all that matters. Since playing well became the priority (step 4), per-spirit
     rules are allowed in the policy itself; `rules3`'s choices are learned by self-play, and a layer 2 rule drawn from an
     author strategy must be named as such, so results that use it aren't read as the search's own finding.
   - Openings depend on the seed (the first explore card is visible), so the table is "what recurs across seeds"; decide
     how many seeds make it stable.
6. **Spirit evaluation** (goal 3 in full): survival and win rate against a cohort of known-balanced spirits at matched adversary
   levels, plus the step 3 simplicity numbers.
7. **Deferred, goal 1:** multi-spirit `AgentGame`, then a bot in a live seat.
8. **Engine bugs found along the way** (`engine-bugs.md`): fix as they block runs; each fix gets a test (or, for a one-line
   guard, a replayed seed) and a log entry. Every crash from the `random`, `rules` and `rules2` runs is fixed; each new policy
   reaches new paths, so run it over the full matrix (37 spirits x 200 seeds, about a minute for a non-search policy) before
   using it. Rulings made while fixing are listed for the author in `engine-bugs.md`. Recurring shape: a mover with an
   unlimited ("all") quota meets a piece that can't move and loops; fix it at the mover's caller, since `TokenMover` lets a
   player pick a frozen piece on purpose (Stubborn Solidity's tests). Other recurring shapes: a handler treating a
   *replaced* piece as added (skip `AddReason.AsReplacement`), and a power assuming a land or piece is still there.
   Status (2026-12-10): every crash from the extras and tuning runs is fixed. Some fixes changed play, not just crashes. Bringer's dream rule applied to
   every destroy; Settle Into Hunting-Grounds froze presence for the rest of the game; a fear card earning the last fear
   card hid a win. So results from before these fixes are slightly off for those spirits.

9. **Engine study (author, 2026-12-10): growth, presence tracks, card plays and innates, with the goal that the policy
   knows how to maximize Powers played.** The author's questions: which card combinations trigger the innates; how much
   energy sustains the card plays over time. Method (decided 2026-12-10, from the author's suggestion), in
   `engine-study.md`:
   - **The measure** (`PowerMeter.cs`, built): per round, a card played counts 1 + cost/2 (0 energy 1, 2 energy 2, 4
     energy 3) and each innate tier whose elements are met counts 1; rounds 1-4 weigh 1.75 / 1.5 / 1.25 / 1 (earlier
     Powers mean initiative). The sum is the **power score**, a column in every CSV. Checked: it ranks `random` (10.0) <
     `rules2` (15.0) < `rules3` (21.4) as their results do, and within a spirit it correlates with the outcome (0.29 on
     average, 0.03-0.73).
   - **The search** (built): `--openings --payoff powers --opening-rounds 4` beam-searches growth, presence track, card
     plays and card draws over rounds 1-4, scoring rollouts by the power score (rollouts stop after round 4; presence
     options are tried once per track slot, since the land matters little here). Run for all 37 spirits x 8 seeds: best
     lines 31.2 against `rules3`'s 21.5 (findings in `engine-study.md`).
   - **The static table** (built, `--engine-table`, `engine-table.md`): each innate tier's element needs against the
     starting hand, and the hand's cost against energy income per energy-track position.
   - **The policy `eng:<n>`** (built): engine decisions in rounds 1-4 chosen by rollouts that maximize the power score,
     everything else `rules3`. Against `rules3` (all spirits, seeds 1-50) it wins on the real outcome: better in 1,069
     games, worse in 685, wins 31 -> 33. Worse for Lightning, Stone and Eyes Watch. About 7 s a game.
   - Next: run `eng:4` on seeds 51-200 (the two restore bugs that broke some of its games are fixed, 2026-12-11), adopt
     it per spirit with the sign-test gate, and check on held-out seeds 201-400. Then distill what it does into cheap
     per-spirit rules (a track schedule, card-pair preferences), so the result doesn't need the search. Answer "how much
     energy sustains the card plays" from the search lines (energy spent and gained per round).

## Open questions

- **Answered: cost and spread** (`baseline-random.md`). A random game costs about 38 ms and asks 33 decisions, so search is
  affordable. The official score does vary (sd about 2), but in the wrong direction for a payoff - see the payoff decision above.
- **Answered in part: the search does win, rarely** (5 of 96 with `mc:10:rules`, all fear victories). Still open: whether it
  wins often enough to rank by win rate. If it only learns to lose later, the openings table (step 5) ranks by survival
  rather than win rate, which is a weaker claim about an opening. Step 4 answers it.
- **Solo under-rates support spirits.** A spirit whose power is handing energy, cards or presence to *other* spirits will score as
  too weak solo when it is fine in a group. A known false negative for goal 3; flag it in the report rather than solve it now.
- **Search under-rates openings that need skilled follow-up,** because the payoff averages over rollouts where its own later play
  was random. Deeper search shrinks this; it does not remove it. Sanity-check the openings table against a spirit the author knows
  well - `strategies/Lightning.txt` and `strategies/thunderspeaker.txt` are the written-down ones.
- **For goal 1, the live seat is a different seam from `AgentGame`.** A live game routes each spirit's prompts through its own
  gateway; `SpiritIsland/Users/UserGateway.cs` looks like the attachment point, but this has not been verified. It also needs
  attach and detach mid-game (`Save()`/`Restore()` cover the state side) and must answer within the prompt timeout that
  `docs/multi-spirit/log.md` mentions. A searching policy is a poor fit for that seat: rollouts would need to decide for the human
  seats, and full-state cloning would read their hands. A conservative heuristic reading only its own observation is the better
  fit, and goal 1's bar is "does not throw the game".
