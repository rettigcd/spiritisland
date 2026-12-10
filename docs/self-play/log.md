# Log

## 2026-12-10 13:05

Design session only; no code written. The author chose this effort over three alternatives (a Unity UI, a Three.js UI, local Stable
Diffusion image generation) and named three goals: a seat-filler for multiplayer, an opening analyst, and a reviewer for new
spirits. See `plan.md` for the goals, the solo-first direction and the design decisions.

What was settled, and why, so it is not re-argued:

- **An LLM in the decision loop is the wrong method here.** `SpiritIsland.Mcp/PLAYING.md` describes a model playing through the MCP
  tools, which is good for learning the rules and finding engine gaps but costs a long conversation per game, so it cannot reach the
  thousands of games goals 2 and 3 need. The agent is plain C#: it costs CPU time, not tokens.
- **An engine fuzzer was proposed and set aside.** Volume random play would turn entries like those in `totest.txt` into output, and
  it is the cheapest thing to build, but it serves none of the three goals, which all need playing strength. It falls out as a
  byproduct of the runner anyway, since volume play crashes on engine bugs whether or not that is the aim.
- **Solo first was the author's simplification**, and it removed a prerequisite: the earlier plan opened with widening `AgentGame`
  to multiple spirits, which solo scope makes unnecessary until goal 1's integration at the very end.
- **A bot in a live seat should not use search.** Rollouts would have to decide for the human seats, and cloning full state would
  read their hands. That pushed goal 1 toward a conservative heuristic and goal 2 and 3 toward search, where the agent plays every
  seat and full-state cloning is legitimate.

## 2026-12-10 16:17

The payoff changed from win/loss to "how close it came". The author pointed out that random play never wins, even over a
million games, so a binary payoff would score every option 0 and the plan's first fallback (ease the difficulty until random
play wins sometimes) cannot work: it loses with no adversary too. The plan now shapes the payoff from the start (rounds survived,
with fear earned, blight left, invaders remaining and the loss `Cause` to break ties), has the runner report those measures
separately, and adds a simple rule-based policy as a second baseline that may actually win.

## 2026-12-10 16:40

The shaped payoff is now the game's official optional score (Rules Reference v1.2, "Scoring (Optional)") rather than a
weighting of our own. Its defeat formula already measures how long it took to lose (+1 per Invader Card drawn), with Dahan and
Blight as tie-breakers, and being the designers' rule it needs no defending. Our additions: fear earned as a further tie-breaker
(the official score ignores it), and inside the search a win always outranks a loss, which the official score does not
guarantee at low difficulty. The runner reports the official score unaltered.

## 2026-12-10 16:28

Step 1 done: the self-play runner, `SpiritIsland.SelfPlay`, and the official score in the engine (`GameScore`).

Decisions made while building it:

- **A new console project, not a mode of the MCP server.** The MCP server's stdout carries its protocol and it is often left
  running (locking its `bin`); a separate exe keeps volume runs out of its way. It references `SpiritIsland.Mcp` for `AgentGame`
  rather than moving the harness, which would have churned the MCP server for no gain.
- **`IPolicy` lives in the runner project for now.** It moves next to `AgentGame` only when a second host (a live seat) needs it.
- **The agent seed equals the game seed,** so one number in a CSV row reproduces a game (`--replay --seed n`).
- **Score in the engine** (`SpiritIsland/Core/GameScore.cs`), as the plan asked. "Per X" is integer division (rounded down).
  Difficulty is the top active adversary level's; no adversary is 0.
- **Fear progress is recorded as fear cards earned plus fear left in the pool,** rather than one blended number.
- **Hangs and crashes become rows, not a stopped run:** a per-game timeout (`Timeout` row, task abandoned), a 20,000-decision cap,
  and engine exceptions read from the game log into an `error` column.

First numbers (River Surges in Sunlight, board A, no adversary, random, seeds 1-200): 0 wins, mean score 2.1 (sd 2.1), mean
3.5 rounds, almost no fear; 45% of games end with River destroyed, the rest Blighted Island. 56 ms per game, 200 games in about
a second on 16 threads; 25 decisions per game, 6.5 options each.

## 2026-12-10 16:36

The first all-spirit run (37 spirits, 200 seeds) killed the runner: a stack overflow in **Bargain of Coursing Paths**. Its two
marked lands each move added pieces to a chosen land; choosing each as the other's destination bounced the pieces forever.
**Fixed** (decision: pieces this effect moves don't trigger it again; the guard lives in the action's scope, because after a
restore the two lands may hold separate token instances). Tests: `SpiritIsland.Tests/Major/BargainOfCoursingPaths_Tests.cs`.

Decision: **games now run in worker processes** by default, because a stack overflow cannot be caught in .NET and would end a
whole run. A dead worker's game becomes a `Crash` row and the worker is replaced; a timeout now kills the game's process
instead of abandoning a task. Checked by building without the fix: the run finished, with Breath of Darkness #98 and #132
recorded as `Crash`. Cost: the 7,400-game run takes 29 s either way.

The run also found 13 other engine bugs, in 43 of 7,400 games (0.6%), listed in `engine-bugs.md` with reproducing seeds. The
error column now unwraps `TargetInvocationException` and names the first frame in our code.

## 2026-12-10 16:37

Step 2, random half: measured, written up in `baseline-random.md`. 0 wins in 7,357 finished games; 38 ms and 33 decisions per
game; games end in rounds 3-5.

**Decision (author to review): the search's payoff for a loss is time survived first, not the official score.** The data shows
the official score falls the longer a game lasts under random play (6.5 for a loss in round 1, 0.6 in round 5): each round
survived adds 1 but costs more in Dahan and Blight, and the top-scoring spirits are the ones most often destroyed early. A search
guided by it would learn to lose fast, the opposite of the author's "how long it took to lose". The payoff is now ordered: win,
then invader cards drawn, then fear cards earned, then Dahan minus Blight. The runner still reports the official score unaltered,
and policies are compared on rounds survived first while nothing wins.

## 2026-12-10 16:42

Step 2, rule-based half: `rules` policy written (`SpiritIsland.SelfPlay/RulesPolicy.cs`) and measured on the same 7,400 games.
Rules: never "Done" while something else is offered; growth reclaims at 1 card in hand, else places presence, else gains a card;
a power's land is the one with the most invaders (City 3, Town 2, Explorer 1); damage goes to the invader closest to dying.
Everything else is random. Against random on the same seeds it does better in 4,475 games and worse in 1,902, survives 0.25
rounds longer on average, and earns about four times the fear (0.65 cards a game). **It won 2 games** (Eyes Watch from the
Trees #2, fear victory at Terror Level 3 in round 7; #102, Terror Level 2 in round 4), the first wins by any policy. Fractured Days is the one spirit it plays worse than random.

Decision: the rules read only what a player sees (hand, board) and option text; they are a baseline, not a project - no more
rules get added unless the search needs a better rollout policy.

Step 4 started: determinization (`InvaderDeck.ShuffleUnrevealed` within each stage, `PowerCardDeck.ShuffleUnseen` keeping pile
sizes, `Fear.ShuffleUnearned`), the payoff (`Payoff.Of`) and flat Monte Carlo (`mc:<rollouts per option>`). A rollout restores
the game from `AgentGame.Save()` in its own task (ActionScope is ambient), reshuffles, takes the option and plays randomly to the
end. One `mc:5` game took 41 s (33 ms a rollout).

Fixed **Call to Guard** (found by the rules run, 20 games): its "damage added Invaders" mod fired on any piece added, so Blight
added to the land was cast to an Invader; it also damaged only one of several Invaders added together. Tests:
`SpiritIsland.Tests/Minor/CallToGuard_Tests.cs`.

## 2026-12-10 16:45

Fixed **Repeat Card for Cost** offering a card twice ("X appears multiple times"; 8 games across 7 spirits in the two
baseline runs, e.g. Gift of Twinned Days granting two repeats). A card already repeated is in the spirit's used actions twice;
the options are now distinct. Test: `SpiritIsland.Tests/Core/RepeatCardForCost_Tests.cs`; the six reproducing seeds now finish.

Step 3 started, built into the search rather than as a separate tool (decision: flat Monte Carlo already estimates every option
at every decision, so measuring "did the choice matter" costs nothing extra). Per game the CSV now has `searched` (decisions with
a real choice), `mattered` (best option beats the worst by more than twice the standard error of the difference, so rollout
noise alone rarely counts) and `meanSpread` (best minus worst, in rounds survived). The console summary adds a line for them.

Also: `mc:<n>:rules` plays rollouts with the rules policy instead of random (a stronger rollout policy should rank options
better, at the cost of slower rollouts).
