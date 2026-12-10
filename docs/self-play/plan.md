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
    game. Only `random` exists so far (same choices as `RandomAgent` for the same seed).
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
- **The shaped payoff is the game's official optional score** (Rules Reference v1.2, "Scoring (Optional)", rulebook p23; also
  `docs/rules.md`), not a weighting of our own. X is the number of players (1 while solo):
  - Victory: 5 x Difficulty, +10 for winning, +2 per Invader Card remaining in the deck, +1 per X living Dahan, -1 per X Blight on
    the island.
  - Defeat: 2 x Difficulty, +1 per Invader Card not in the deck (discard plus the face-up cards under Invader Actions), +1 per X
    living Dahan, -1 per X Blight on the island.

  On a defeat the invader-card term is rounds survived, so the score is "how long it took to lose", with Dahan kept and Blight
  added as the tie-breakers; on a victory the +2 per card left rewards winning fast. Being the designers' own rule, it is defensible
  and comparable with how people score real games. Difficulty is `AdversaryLevel.Difficulty`; nothing in the code computes a score
  yet. Three adjustments, all ours:
  - **Fear earned is a separate tie-breaker.** The official score ignores fear, so a loss that nearly reached a fear victory scores
    the same as one that did not. Fear earned (progress toward the next terror level) breaks ties after the official score.
  - **Inside the search, a win always outranks any loss.** The official score does not guarantee this: at difficulty 0 a late win
    with heavy Blight can score below a long loss with many Dahan. The search compares (won, official score, fear earned) in that
    order; the runner still reports the official score unaltered.
  - **Difficulty only matters across setups.** Within one setup it adds the same constant to every game, so it ranks nothing there;
    it matters for comparing across adversary levels (goal 3).

  Only as a last resort hand-write a mid-game state evaluator with truncated rollouts, which is the point where the method stops
  being domain-free.
- **The search's internal payoff and the reported metric are separate.** The search uses the ordering above; the runner reports
  the official score and each of its parts (win rate, invader cards drawn, Dahan, Blight) plus fear earned as separate columns, so
  the tie-breaking choices cannot contaminate the goal 2 and goal 3 numbers. Win rate becomes the headline once a policy wins at
  all; until then it reads 0% and the official score carries the comparison.
- **A simple rule-based policy may be a better baseline than random.** For example: always grow, play the cheapest cards, target
  the land with the most invaders. It is cheap to write, it may win sometimes (giving win rate a signal), and it is a fairer
  yardstick for the search to beat than a policy that never wins.
- **Start flat, not tree.** Flat Monte Carlo - try each option N times with random rollouts, take the best - is about a dozen
  lines on top of `RandomAgent` and already gives a real strength number against the baseline. Add the UCT tree only if the flat
  version earns it; games here run dozens of decisions deep, so a tree may go thin fast.
- **Once a tree exists, play the most-visited option, not the best average.** A small sample that got lucky outranks a large
  honest one otherwise.

## Next steps

Steps keep their numbers as they finish, so the log's references to them stay valid (step 1, the runner, is done).

2. **Baseline measurement.** From the runner's output: cost of one game, decisions per game, decisions per round, and how the official
   score and fear spread per setup. These numbers decide whether search is affordable and whether the score varies enough to rank
   options - if most random games score the same, the tie-breakers carry more weight than planned. Then the rule-based baseline,
   measured the same way on the same seeds.
3. **The "too simple" metric** (goal 3's cheap half, and it needs no playing strength): decisions actually offered per round, the
   branching factor at each, and - the real signal - how much the outcome varies across the options at a decision (the official
   score while nothing wins). A spirit whose outcome is insensitive to its choices has no decisions in it, whatever the option count
   says.
4. **Flat Monte Carlo with determinization**, measured against `RandomAgent` and the rule-based baseline on identical game seeds.
   Then UCT only if it earns it.
5. **Openings table** per spirit: enumerate opening lines (growth group sequence, presence placements, early card plays), hold the
   downstream policy fixed, rank by win rate with intervals.
6. **Spirit evaluation** (goal 3 in full): win rate against a cohort of known-balanced spirits at matched adversary levels, plus
   the step 3 simplicity numbers.
7. **Deferred, goal 1:** multi-spirit `AgentGame`, then a bot in a live seat.

Steps 2 and 3 stand alone and are worth having whatever happens to the search.

## Open questions

- **Unknown: cost of one random game, and decisions per game.** Decides whether search is affordable. Step 2 answers it.
- **Unknown: how the official score spreads.** Random play's win rate is known to be 0; what is not known is whether the score
  (and fear, its tie-breaker) varies enough across games to rank options. Step 2 answers it.
- **Unknown: whether the search ever wins.** If it only learns to lose later, the openings table (step 5) ranks by survival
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
