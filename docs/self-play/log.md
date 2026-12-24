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

## 2026-12-10 16:52

Step 4, first measurement (`search-flat-mc.md`): `mc:10` on River, Lightning and Vital Strength, seeds 1-32, against `random`
and `rules` on the same 96 games. It beats random in **all 96** and `rules` in 87 (worse in 9); survives 5.9 rounds against 4.1
(random) and 4.6 (rules); earns about 8 times random's fear. **No wins.** About 100 s a game (33 ms a rollout), 12 minutes for
the 96 on 16 cores. The official score rises with it too (1.0 random, 2.7 mc:10), so it only falls with survival among weak
policies' early losses. Next: rules rollouts, more rollouts, and a shortlist to spend rollouts where they decide something.

Seven more engine bugs fixed, each found by the runner, each with its reproducing seeds replayed to a normal end:
- **A Circuitous and Wending Journey** (Finder, 24 games): a land with no presence gave the push quota an empty group.
- **AsyncEvent** (Finder, 3 games): an end-of-action handler that added another threw "Collection was modified". Handlers added
  meanwhile now run too; ones removed before their turn don't. Tests: `SpiritIsland.Tests/Core/AsyncEvent_Tests.cs`.
- **A Pall Upon the Land** (Ocean's Hungry Grasp, 8 games): Ocean's presence in the ocean made her "on the board" with nothing
  to pick. Decision: only presence in the board's lands in play can be destroyed by it.
- **Dry Wood Explodes in Smoldering Splinters** (Grinning Trickster, 5 games): resolved by Let's See What Happens during Fast, it
  tried to wait for Slow but was never in play. Decision: the "pay 1 to make it Fast" question is only asked when it was played.
- **Replacing a damaged piece** (`Space.ReplaceHumanAsync`; Dissolve the Bonds of Kinship and others, 4 games): the new piece
  keeps the damage (Rules Reference) and may arrive dead; it is now placed and immediately destroyed, with its fear. Tests:
  `SpiritIsland.Tests/Core/ReplaceKeepsDamage_Tests.cs`.
- **To Dream a Thousand Deaths** (Bringer, 3 games): a Dahan its power "destroyed" was hidden for the action and brought back
  still dead; it now comes back undamaged, and each hidden piece keeps its own copy (the loop variable was shared).
- **Call on Midnight's Dream** (Bringer, 6 games): offered to play the new Major after it had been the card forgotten to gain it.

`engine-bugs.md` now lists the 9 still open (16 games of 14,800).

## 2026-12-10 16:54

Two more engine bugs fixed (reproducing seeds replayed to a normal end):
- **Cmd.DestroyPresence** (Breath of Darkness, Towering Roots; 3 games): with no presence left the choice came back null.
  Nothing is destroyed then.
- **PlacePresence** (Sun Bright Whirlwind, 1 game): when nothing was actually placed it still raised `Placed` with a null, which
  A Stiff Wind at Their Backs read. The event is now raised only for a real placement.

Looked at and left open: Hearth Vigil's "countToReplace -1" is a Dahan count that had already gone negative on the land - the
crash is where it is noticed, not where it happens; it needs its own hunt.

Also added `sh:<n>[:rules]`: the same rollout budget as `mc:<n>`, spent by successive halving (each round splits its share over
the options still in, then drops the worse half). The step 3 "mattered" test now uses each option's own rollout count.

## 2026-12-10 17:19

Step 4: **rules rollouts win games.** On the same 96 games (River, Lightning, Vital Strength; seeds 1-32), `mc:10:rules` beats
`mc:10` in 72 (worse in 22), survives 7.1 rounds against 5.9, and **wins 5**: Lightning #13 #16 #18 #24 and Vital Strength #24,
all fear victories (Terror Level 2-3, rounds 5-8). These are the first wins by a search. Successive halving (`sh:10`) gained
nothing at this budget (50 better, 45 worse). Decision: `mc:<n>:rules` is the search to build on; halving stays available but
is not the default. Details in `search-flat-mc.md`.

Noted for step 3: "choices that mattered" moves with the policy (River / Lightning / Vital: 35/41/43% under `mc:10:rules`,
25/25/30% under `sh:10`), so spirits are only comparable within one policy and budget.

Hearth Vigil's negative Dahan count: skipping non-positive counts in `HearthToken.Foritfy_RemovedPresenceAsync` only moved the
crash, so the count stays negative - real state corruption, near a Ravage that destroys Hearth's last presence in a land.
Reverted; still open in `engine-bugs.md`.

## 2026-12-10 17:26

Fixed four more engine bugs from the baseline runs; each failing game now plays to a normal defeat, and all 1900 engine tests pass.
- **Reclaim 1 instead of discard** offered cards that had already left play (Starlight #63, Fractured Days #167). It now offers only cards still in play or in the discard pile.
- **Vitality** tried to cancel Blight that was being moved in, which the engine forbids (Towering Roots #82). Decision: Vitality stops added Blight only. This is flagged for the author in `engine-bugs.md`.
- **Hazards Spread Across the Island** copied Many Minds' presence-Beast itself (Many Minds #127). It now adds an ordinary Beast.
- **Absorb Corruption** did not await its blight removal, so Grinning Trickster's presence-destroy decision was left hanging (Trickster #199). Also, Cleaning up Messes is a Drag now skips Let's See What Happens, as its text says.
Still open: Hearth Vigil (negative Dahan; T@2 removal; a 20,000-decision loop).

## 2026-12-10 17:42

Fixed the last three engine bugs from the baseline runs, all Hearth Vigil. Every crash those 14,800 games found is now fixed, and each failing game replays to a normal defeat. All 1902 engine tests pass, including 2 new ones.
- **Negative Dahan count** (5 games). A Dahan whose damage only Hearth's +4 was holding up, destroyed in a Ravage, was destroyed twice: once when it lost the bonus, then again by the removal. Decision: a Dahan destroyed anyway is destroyed once; one moved out dies on the way and nothing arrives. Flagged for review. Tests: `FortifyHeart_Tests`.
- **"Cannot remove 1 T@2"** (#23). Keep Watch for New Incursions took a strifed Town losing its Strife mid-Ravage (a replacement) for a new invader, and destroyed it under the Ravage. It now ignores replacements.
- **20,000-decision loop** (#46). Loyal Guardian offered "all presence still there", but presence frozen by Settle Into Hunting-Grounds never left. It now offers the count present at the start. (A general fix in `TokenMover` broke Stubborn Solidity's deliberate "pick a frozen piece, use up quota" behavior, so I kept the fix local.)

## 2026-12-10 17:47

Step 4: added a threat-aware rules policy, `rules2`, as a candidate rollout policy. It adds two rules to `rules`, both read from the face-up invader cards:
- Power targets weight a land's invaders Ã—3 where the Ravage card matches it, and +2 where the Build card does.
- Pushes move invaders out of lands about to Ravage or Build, into lands that aren't.

On its own, over all 37 spirits Ã— 200 seeds (board A, no adversary), it beats `rules` on the same games: 2,337 better, 1,271 worse. Mean rounds survived rise from 4.08 to 4.24, and the official score from 1.44 to 1.60. It wins 1 game to `rules`' 2. Next: does it make better rollouts (`mc:10:rules2` against `mc:10:rules`)?
Also, `rules` re-run on today's engine: 7,400 games, 0 errors, so the engine fixes hold. `rules2` reaches new paths and found 4 new bugs (5 games), listed in `engine-bugs.md`.

## 2026-12-10 17:53

Fixed the 4 engine bugs the `rules2` run found. Each game now replays to a normal defeat. All 1904 engine tests pass, including 2 new ones (`BlisteringHeat_Tests`).
- **Unearth a Beast of Wrathful Stone** searched the island for its own marker. Cast on the Endless Dark (Breath of Darkness #2, #26), the marker isn't on the island. It now uses its own target.
- **Pieces Escape** ("all pieces") had an unlimited quota and no Done. Presence frozen by Settle Into Hunting-Grounds never left, so it was offered forever (Breath of Darkness #66). It is now capped at the pieces in the Endless Dark at the start. This is the same pattern as Loyal Guardian.
- **Keep Watch for New Incursions**, used twice on one land, damaged a Town that the first use had already destroyed (Hearth #23). It now skips invaders that are no longer there.
- **Blistering Heat** destroyed a damaged invader killed by its -1 Health before it had arrived (Rising Heat #25). It now destroys it after it lands.
Pattern noted: three loops so far came from "all"/unlimited movers meeting pieces that can't move. A general fix in `TokenMover` (stop offering a refused piece) conflicts with Stubborn Solidity's tested behavior, so each one is fixed where it starts.

## 2026-12-10 17:56

Step 5: built the openings search (`--openings`, `SpiritIsland.SelfPlay/Openings.cs`).
Decision: **beam search, not enumeration.** River's round 1 alone has about 7 growth Ã— 18 Ã— 32 placements Ã— 15 card plays, roughly 60,000 lines, and each line needs dozens of rollouts.
- The search walks the round-1 opening decisions (growth, presence placement, cards played). It scores every option of every kept line by K rollouts and keeps the best B lines.
- The `--policy` plays everything else, so the downstream play is held fixed.
- The finalists, plus the policy's own opening (the yardstick), are re-scored with fresh rollouts. Picking the best of many noisy scores favors the lucky ones, and fresh samples remove that bias.
- The summary takes the land out of each pick ("2 energy => A4" becomes "2 energy"), because lands vary by seed.

Smoke test (River #1, tiny budget): the policy's own opening was the best finalist. `Rollout` now also accepts no first option.

## 2026-12-10 17:57

Step 4: `mc:20:rules` (twice the rollouts) on the 96 benchmark games, compared with `mc:10:rules`. Details are in `search-flat-mc.md`.
- **Wins rose from 5 to 8**, all Lightning, which now wins 25% (95% interval 13â€“42%).
- Rounds survived rose from 7.0 to 7.4; Vital Strength gained a full round.
- Game by game it is nearly even: 49 better, 43 worse.
- Cost: 2.5 times the time.

Decision: budget still pays but slowly, so better rollouts stay the main lever (`mc:10:rules2` is running), with UCT still not needed yet. The "choices that mattered" figure rises with budget (less noise), so step 3 must compare spirits at one fixed policy and budget.
One engine error appeared: River #24, "SI01: Disposing Spirit_Power but .Current is Invader". It ran on the build from before today's fixes; a replay on the current build is running.

## 2026-12-10 18:06

Fixed the engine error `mc:20:rules` hit (River #24, "SI01: Disposing Spirit_Power but .Current is Invader"). Manifest Incarnation makes the invaders Ravage. When a stopper skipped that Ravage, `RavageBehavior.Exec` returned without disposing its Invader scope, so the power's scope failed to dispose. The scope is now disposed however the Ravage ends. Habsburg's Migratory Herders never disposed its scope at all; it now does.
The replay finishes as a normal defeat. All 1905 engine tests pass, including the new `RavageScope_Tests`, which fails without the fix.

## 2026-12-10 18:15

Step 4: `mc:10:rules2` on the 96 benchmark games, against `mc:10:rules` (95 in both). Details are in `search-flat-mc.md`.
- **Survival improved more than doubling the budget did:** 7.05 â†’ 7.75 rounds, better in 56 games and worse in 38. It also beats `mc:20:rules` (7.4 rounds) at about half the cost.
- **Wins fell from 5 to 3.** That's few games, but plausible: `rules2` defends the land about to Ravage, while Lightning wins by fear.

Decision: `rules2` becomes the default rollout policy when survival is the measure (the openings table). Win rate needs a different lever. Candidates: fear-aware rules, or a payoff that weighs fear progress higher once the Terror Level is close.
New engine error: River #31 (`mc:10:rules2`) failed restoring a save (`SpaceSpecByLabel`: no space with that label). A replay is running.

## 2026-12-10 18:43

Stopped the all-spirit step 3 survey at about 100 of 296 games. Four of its workers held 77 GB between them, all memory on the author's 64 GB machine. They were games stuck in loops, on the build from before today's fixes, each growing its history for up to an hour, the time limit I had set. Added a memory cap per worker: `--max-memory`, default 2 GB. A worker past it is killed and its game recorded as `OutOfMemory`, like a timeout. A search worker normally stays under 100 MB. Checked with a 10 MB cap: the game is killed at the first 2-second check.
Lesson: a long time limit needs a memory limit beside it.

## 2026-12-10 18:43

The author gave River's strategy, saved as `strategies/River.txt`:
- Growth 2 in rounds 1-3, taking presence from the card-play track. Reclaiming River's Bounty supplies the energy.
- Round 3: either both presence from card plays, or one from card plays and one from energy.
- Powers aim at preventing builds: push invaders to the coast, isolate untouched lands, load Dahan into lands about to Ravage.

Decision (agreed with the author): strategies are a check and a competitor, not an input to any policy. That keeps step 5 and step 6 results untainted.
Next: run the openings search on River and compare it with this strategy.

## 2026-12-10 18:48

Fixed two Weave Together the Fabric of Place bugs that `mc:10:rules2` found in River #31. In both, the live game and a reloaded copy disagreed, so search rollouts failed.
- **The joined land was not saved:** a game saved while two lands were woven could not be loaded. The island's save now records woven lands, and restore weaves them again. This also affected the web app's save/load. Test: `Island_SavedWhileWoven_RestoresTheWovenLand`.
- **Splitting the land up left the neighbors linked to it.** The undo passes a new object equal to the woven land, and `Board.Remove` disconnected that object (which has no links) instead of the board's own. The woven land stayed reachable, for example as a target. `Board.Remove` now uses the board's own instance. Test: `Unweaving_LeavesNoLinkToTheWovenLand`, which fails without the fix.

All 1908 engine tests and 257 web tests pass (the web run predates the second fix, which only touches the board).

## 2026-12-10 18:50

Step 5, first real run: River openings (round 1 only, 8 seeds, rules2 rollouts, 8 rollouts per option, beam 4, 64 final rollouts). It took 1 minute. Against the author's River strategy (round 1: growth 2, both presence from the card-play track):
- **Growth 2** was the best line's growth in 5 of 8 seeds; "gain a card, place 1 presence at range 2" in the other 3.
- **Card-play track first** in 6 of 8. **Both presence from card plays** (the author's exact round 1) in 2 of 8. One from each track in 3.
- The best opening beats `rules2`'s own by 0.8 invader cards on average, clearly (2 SE) in 7 of 8. The opening matters, and the search finds better ones than the rules do.

Changes:
- `--opening-rounds` (the author's strategy covers rounds 1-3).
- The summary now counts, pick by pick, what the best lines chose.
- `Abstract` drops the " [2]" that tells apart options with the same text, which had split identical growth choices.

## 2026-12-10 18:57

Step 5, River over 3 rounds (16 seeds), and the author's strategy tested against it. Details are in `openings-river.md`.
- **The free search mostly agrees with the author.** It takes presence from the card-play track (16 of 22 picks in round 1, 21 of 22 in round 2) and chooses growth 2 in round 2 (12 of 16). In round 3 it mostly reclaims; that may be an artifact of the downstream policy.
- **Added `--only <regex>`,** which searches only within a given strategy. With the author's line (growth 2 in every round, presence only from card plays), survival is even with the free search.
- **The author's line is the only River play that has ever won:** 5 of 1,024 rollouts. The free search's best lines won none.

Decision: the search's next weakness to fix is that it can't see rare wins. 8 rollouts per option almost never contain a 0.5% win, and the payoff ranks survival first. Plan updated with the options.

## 2026-12-10 19:15

Step 5, River openings with more rollouts and with a progress payoff (same 16 seeds, 3 rounds). Details are in `openings-river.md`.
- **32 rollouts per option** (instead of 8): growth 2 in both rounds 1 and 2, with presence from the card-play track, became the best line in 12 of 16 seeds (5 with 8 rollouts). That is the author's rounds 1-2. It scores 8.13 invader cards, against 8.00 for the author's line and 7.47 at 8 rollouts. It took 17 minutes.
- **Added `--payoff progress`**, where a fear card counts as much as a round survived; it is passed to worker processes through the environment. It changed little: 2 wins against 0, with similar growth.

Decision: rank openings by survival, with 32 rollouts per option. Wins are too rare (0.5% at most) to rank by.
Still open: in round 3 the search reclaims, where the author grows again.

## 2026-12-10 19:58

Author's decision: the priority is a policy that plays a spirit well; the "too simple" metric (step 3) is on hold. I stopped the all-spirit survey.
Plan for strength:
- The lever that has paid most is better rollouts (`rules2` beat doubling the rollouts).
- Next is `rules3`. Each new rule must first beat `rules2` on its own (7,400 games, about a minute), then as rollouts on the 96 benchmark games (`mc:10:rules3` against `mc:10:rules2`).

## 2026-12-10 20:24

Step 4, per-spirit play, layer 1 (details are in `rules-extras.md`).
- Added four extra rules to `rules2`, switchable in any subset: `track` (presence from the card-play track), `reclaim` (reclaim once affordable cards run short), `site` (presence where presence already is), `threat` (presence where invaders are). Alone against `rules2` on all spirits: `track` helps most (2930 better / 1695 worse), `threat` is even. All four: 3867 / 2352.
- The effects differ a lot by spirit, so I tuned the subset per spirit: all 16 subsets on seeds 1-200, best mean per spirit, checked on seeds 201-400.
- Result, on the held-out seeds: `rules2` 5.27 invader cards, all four 5.49, per-spirit 5.55; better than `rules2` in 3,732 games, worse in 1,913.

Decision: per-spirit subsets become the policy **`rules3`** (`SpiritProfiles.cs`; a spirit not listed gets all four). Running `rules3` itself on seeds 201-400 reproduces the tuned numbers exactly.
Next: `mc:10:rules3` against `mc:10:rules2` on the 96 benchmark games (running), then layer 2 (hand-written rules for single spirits).

## 2026-12-10 20:27

Step 8. The extras runs (16 policies x 14,800 games) reached 17 new engine bugs. They are listed in `engine-bugs.md`, most frequent first.
Fixed the first: **a fear card that earns the last fear card**. The engine went on resolving the next card at Terror Level 4 and crashed ("Level4 not found"). It should have declared victory.
- `InvaderPhase` (and the multiplayer `InvaderGates`) now check win/loss after each fear card.
- Test: `Fear_Tests.FearCard_EarningTheLastFearCard_WinsBeforeTheNextCardResolves`, which fails without the fix.
- All 5 crashed seeds (Bringer, Devouring Teeth, Eyes Watch) are now **wins**: the crash had been hiding victories.

## 2026-12-10 20:31

Step 8, three more engine bugs fixed:
- **Badland damage never counted down** (`Space.UserSelected_ApplyDamageToSpecificTokensAsync`). With badlands, Veil the Night's Hunt (and Shroud's cards) asked for "badland damage (1 remaining)" again and again, until the invaders ran out, then threw "more damage than we have available". Test: `VeilTheNightsHunt_Tests.Badlands_AddOnlyTheirOwnDamage`, which fails without the fix.
- **Relentless Gaze, "Changing Count not allowed for MovedTo"**: Consider a Harmonious Nature's replacement of Blight tried to cancel Blight being pushed in. It now applies only to Blight added: the same ruling as Vitality, listed for the author.
- **Relentless Gaze, out of memory**: Scorching Convergence moved "all" Presence with an unlimited quota. Presence frozen by Settle Into Hunting-Grounds never moved, so it looped. The quota is now a count. This is the same recurring shape, fixed at the caller.
All the crashed seeds I reran now end normally.

## 2026-12-10 20:37

Step 8: **Settle Into Hunting-Grounds froze the spirit's presence for the rest of the game.**
- Its freeze is an island mod, and it ended through `IRunWhenTimePasses`, which island mods never run. So the presence could never move again, and the beast and badland stand-ins stayed.
- With the Behemoth's "move all" (The Behemoth Rises), the frozen Incarna looped until 20,000 decisions.

Fixes:
- The freeze is now `IEndWhenTimePasses` plus per-land cleanup.
- `Tokens_ForIsland` gives every land's time-passes cleanup a snapshot of the island mods, so cleanup still sees a mod that ends in the same pass. Before, it depended on the order of the lands.
- The Behemoth's quota is a count, not "all".

Test: `SettleIntoHuntingGrounds_Tests.EndsWhenTimePasses`, which fails without either part. The full suite passes (1,912). The Behemoth and damage seeds I reran now end normally.

## 2026-12-10 20:46

Step 8, four more engine bugs fixed (the full suite passes: 1,916):
- **Sitting out a Ravage** (`SitOutRavage`). Two Ravages in one action both sat out the same pieces (A Single Alluring Lair), and the end-of-action restore then ran twice, leaving negative counts. The negative counts surfaced as several different crashes: "Removing Count cannot be < 0" (Lure, Thunderspeaker), "We don't store dead counts" (Bringer), and the strife/`countToReplace` errors (Wandering Voice). Now a piece already sitting out isn't sat out again, and the restore covers only the pieces still sitting out. Checked on the replayed seeds.
- **SaveDahan** ("destroy fewer Dahan"). With fewer Dahan in the land than the allotment, re-saving gave a negative count. This is a one-line clamp, checked on the replayed seeds (Shifting Memory, Sun Bright).
- **Call to Guard** damaged an Invader that was only replaced (losing Strife mid-Ravage); it now ignores replacements, like Keep Watch. Test: `CallToGuard_Tests.InvaderLosingStrife_IsNotAdded`, which fails without the fix.
- **Melt Earth into Quicksand** now acts only on pieces moved in (its text). It also destroys whatever the arriving piece became, so it no longer throws when the piece has changed. New `MeltEarthIntoQuicksand_Tests`; the "built" test fails without the fix. The Hearth crash (seed 83) is fixed, but the test doesn't reproduce its exact trigger.

## 2026-12-10 20:47

Step 8: **Sunset's Fire Flows Across the Land** offered to pay 1 Energy for damage in an adjacent land even when no adjacent land had an Invader. It took the Energy, then threw. Found by `mc:10:rules3` (Lightning #6). It now offers only when there is a target. Test: `SunsetsFireFlowsAcrossTheLand_Tests`, which fails without the fix.
The Wandering Voice strife crash (#80, #322) was another symptom of the sit-out bug fixed earlier.

## 2026-12-10 20:53

Step 8, four more crashes fixed. Each is a missing "nothing there" case, checked on the replayed seeds; the full suite passes (1,917):
- **Slow Dissolution of Will** (blight card) with all of the spirit's Presence in a land in Absolute Stasis: nothing to replace, so it now does nothing.
- **Growth Through Sacrifice** used on yourself, destroying your last Presence: no land left to choose, so it now does nothing.
- **Storm-Swath** after Mists Shift and Flow moved the Sacred Site into the target land: there was no origin land left. The target is now the origin. With no land adjacent to both, it skips that land.
- **Sweep Into the Sea** targeting the Endless Dark, which has no way to an Ocean: it now does nothing there, as the code already intended.

One bug stays open: Finder's gateway when one end is woven into another land (2 games). The diagnosis is in `engine-bugs.md`.

## 2026-12-10 21:00

Step 8:
- **Bringer's To Dream a Thousand Deaths applied to every "destroy", not only Bringer's Powers.** Fear cards' destruction, for example, became pushes and Fear. With Panic (Strife lowering health), a town already at 0 health was then pushed, and placing a dead piece threw. It now checks `ActionIsMyPower`. Test: `ToDreamAThousandDeaths_Tests.NotMyPower_DestroysNormally`, which fails without the fix. This changes how Bringer plays, so Bringer's earlier numbers are a little off.
- Scorching Convergence: my earlier quota fix threw when the target land was the only origin (no other origin). Fixed.

Rerunning every crashed game from the extras runs (104) on the current build: 102 now end normally. The 2 left are the open Finder gateway bug. The full suite passes (1,918).

## 2026-12-10 21:01

Step 4: **`mc:10:rules3` on the 96 benchmark games wins 10** (Lightning 7, River 2, Vital Strength 1), against 3 for `mc:10:rules2` and 5 for `mc:10:rules`. Rounds rose from 7.77 to 8.05, better in 55 games and worse in 37. Details are in `search-flat-mc.md`.
- River won under search for the first time (seeds 3 and 24).
- 10 games passed the 300-second timeout. They were long games, not hangs, and I reran them with `--timeout 1800`.

Decision: `mc:<n>:rules3` is the search to build on. Search runs use a longer timeout from now on.

## 2026-12-10 21:03

Step 4, per-spirit play: a fifth extra rule, **`elements`**. Choosing a card to play, it prefers the card whose elements cover most of what the spirit's unmet innate tiers still lack. Until now, card plays were random.
Alone against `rules2` (all spirits, seeds 1-200, on the fixed engine) it is even overall: better 2,735, worse 2,662. Per spirit it differs: Grinning Trickster 105/65 and Downpour 94/58 gain, while River 55/100 and Fractured Days 35/108 lose.

Decision: `elements` joins the per-spirit tuning. The matrix grows to 32 subsets.
Also rerunning the 16-subset matrix on the fixed engine; the first runs have had 0 crashes.

## 2026-12-10 21:21

Step 4, more extra rules for the prompts the policy still answered at random. Counted over 24 games: draws 76, gathers 55, forgets 47, card picks 78, Blight cascades 40.
- `gather`: gather Dahan from safe lands and Invaders from threatened ones. Against `rules3` on seeds 1-200 it changes few games (331 better, 351 worse). Not adopted.
- `minor` / `major`: always draw that type. `minor` 3,019 / 2,742 (slightly better); `major` 2,533 / 3,101 (worse).
- `pick`: keep the drawn card that does most for unmet innate tiers, and forget the one that does least: 2,477 / 2,334.
- **`blight`**: Blight that cascades, or is added where the player chooses, goes to the land with least Blight, then least own Presence, then fewest Dahan. **1,670 / 692, +0.18 rounds**: the clearest gain of any single rule so far.
- `rules3+extra` now means each spirit's tuned extras plus that one, so a new rule can be tested on top of the tuned policy.
Decision: test each new rule as `rules3+rule`, then fold it into the per-spirit tuning.

Step 8, two engine bugs these runs found:
- **Strife lowering Health** (Panic): adding Strife to a damaged Invader made it arrive already dead, and the engine refused to place it. It is now destroyed on arrival (`Space.SinkAsync`). Test: `FixedBugs_Tests.StrifeLoweringHealth_DestroysADamagedInvaderThatGainsStrife`, which fails without the fix.
- **Returning destroyed Presence to a track** (`Cmd.ReturnUpToNDestroyedToTrack`, Volcano's Powered by the Furnace of the Earth) never worked. It took the larger of N and the destroyed count, where it should take the smaller, and it moved the piece onto a track, which can't take one. Test: `PresenceDestroyed_Tests.ReturningDestroyedPresence_UncoversATrackSlot`, which fails without the fix.
Full suite: 1,920 pass.

## 2026-12-10 21:30

Step 8: **Finder's gateway with one end woven** is fixed, the last open bug. Weave Together detaches the original lands until time passes. They keep their own pieces and mods, but saving looked them up by label among the island's lands only, and threw. Label lookups (`GameStateSerializationContext`) now also search the original lands inside woven lands. Test: `HookActionList_Tests.Gateway_SavedWhileAnEndIsWoven_RestoresItself`, which fails without the fix. Finder #308 now ends normally under both policies.
The bug list is empty. Full suite: 1,921 pass.
Also added `SELFPLAY_PROFILES`: a JSON file of per-spirit extras that overrides `SpiritProfiles` without a rebuild, for tuning.

## 2026-12-10 21:31

Step 8: rerunning the crashes from the new 32-subset matrix on the current build, all but one were already fixed. The new one: a **Blight block** (`BlockBlightToken`) tried to cancel Blight being gathered in (Devouring Teeth #86, Entrap the Forces of Corruption). It got the same ruling as Vitality: only added Blight is stopped. Checked on the replayed seeds; listed for the author.

## 2026-12-10 21:42

Step 4: the greedy per-spirit tuning finished and became `rules3`. Starting from each spirit's best of the 32 subsets of the core extras, `blight`, `pick`, `minor` and `major` were each added if they raised that spirit's mean payoff on seeds 1-200. Adopted: `blight` 36 spirits, `minor` 16, `pick` 14, `major` 4. Held-out seeds 201-400: invader cards out 5.22 (`rules2`) -> 5.55 (32-subset table) -> **5.80**; wins 4 -> 8 -> **15** (12 of them Eyes Watch); better than `rules2` in 4,998 games, worse in 1,688. `SpiritProfiles.cs` regenerated. Serpent did worse on the held-out seeds (5.37 -> 5.03): its additions were noise.

Step 8: the tuning runs hit three new crashes, all fixed with tests:
- Ocean's Hungry Grasp #118, #335: `Board.Ocean` cast to `SingleSpaceSpec`, but Weave Together the Fabric of Place had joined the Ocean to a land. `Board.Ocean` now returns the space holding the board's Ocean, woven or not (ruling in `engine-bugs.md`).
- Downpour #187: unweaving an empty land built a quota with no token classes. Skipped when there is nothing to distribute.
- Fractured Days #347: Pact of the Joined Hunt on a spirit with no lands. Now does nothing.

## 2026-12-10 21:48

Step 4: counted which prompts `rules3` still answers at random (37 spirits x 2 seeds): resolve order of Fast/Slow actions (1,040), Gather (180), the choices a blight card makes the player take for the Invaders (Build / Add Town or City / upgrade, about 350), Select Power Option (48). Added two extras: **`adverse`** (choices for the Invaders go where they harm least: not about to Ravage, then not about to Build, then no Blight, then fewest Dahan) and **`aim`** (the spirit's own "Select space to" damage/Strife/destroy/remove goes to the most Invaders). As `rules3+rule` against `rules3`, seeds 1-200: `adverse` 224 better / 122 worse, `aim` 210 / 141. Running them through per-spirit greedy tuning.

## 2026-12-10 21:57

Step 4: per-spirit greedy tuning of `adverse` and `aim`: 24 and 26 spirits took them on seeds 1-200, but on held-out seeds 201-400 nothing moved (payoff mean 5.997 -> 6.000, invader cards 5.79 -> 5.80, wins 15 -> 15). Decision: not adopted, `SpiritProfiles` unchanged; the choices were training noise. A third extra, **`order`** (resolve Gather cards first, Damage/Destroy cards last, by card text), is worse outright (1,683 better / 1,768 worse, wins 44 -> 22): not adopted. Lesson recorded in the plan: the next rule should target a frequent prompt, or be spirit-specific.

Step 8: `order`'s runs found an engine loop: Finder's **Open the Ways** was offered again right after it resolved, so a policy that always picks it never ends the phase (12 games hit the memory cap). It is now offered only when Finder's last action was something else ("once between Actions"); test `Finder_Tests.OpenTheWays_OnlyOnceBetweenActions`, ruling in `engine-bugs.md`.

## 2026-12-10 22:07

Step 4: re-tuned `gather`, `adverse` and `aim` per spirit with a significance gate (adopt only if better in significantly more games than worse on seeds 1-200, sign test z > 1.64). Few spirits took them (2, 8, 4), and held-out seeds 201-400 did not move (payoff mean 5.997 -> 5.992, wins 15 -> 14). Decision: none adopted; `rules3` stays as tuned. The gate is the better tuning method from now on (fewer noise adoptions).

Step 8: Finder #151 (`rules3`): saving threw "No land labelled 'A3:A4'" when Finder's gateway had an end on a woven land that had since been unwoven. That end no longer exists, so the gateway links nothing in play; it is now saved as none. Test `Spirit_Tests.FinderOfPathsUnseen_GatewayOnAnUnwovenLand_IsSavedAsNone`.

## 2026-12-10 22:09

Step 4: `mc:10:rules3` with the re-tuned table, on the 96 benchmark games (`--timeout 1800`, no errors, 26 minutes): 11 wins against 10 with the old table, 8.25 rounds against 8.04, better in 55 games and worse in 40 (95 finished in both). Better rollouts still help the search, by less than they gained alone. Next to measure: more budget (`mc:20:rules3`).

## 2026-12-10 22:27

Step 4: two Growth extras. **`energy`** (when the hand has enough cards but too few are affordable, take the growth that gains most Energy): 612 better / 377 worse against `rules3`, +0.03 rounds. **`cards`** (gain a Power Card when the hand is no bigger than the plays per turn): 1,229 / 1,344, wins 44 -> 36, not adopted. `energy` goes to gated per-spirit tuning.

Step 8: `cards`' runs found a real rules bug in Ravage (Rising Heat #127): removing Strife from several identical strifed Invaders called `ReplaceAsync(orig, count, ...)`, which replaces **one** piece with `count`. So with 2 strifed Towns, 1 kept its Strife and a third Town appeared; here the Ravage then threw, because Blistering Heat had also changed the arriving Town and the Ravage's own tally pointed at a piece that wasn't there. Fixed: Strife is removed one piece at a time, and the Ravage tallies the pieces that actually arrived. Test `Strife_Tests.Ravage_RemovesStrifeFromEachOfSeveralIdenticalInvaders`. Rare in practice: 1 of 7,400 `rules3` games changed. The "Cannot remove" exception now names the land and its pieces.

## 2026-12-10 22:29

Step 4: extra **`costly`** (play the most expensive affordable card first; the tie-break under `elements`). Even overall against `rules3` (1,782 better / 1,723 worse, wins 44 -> 33) but strongly spirit-dependent: Lightning +67 net games, Stone +56; Serpent -44. To be tuned per spirit (gated) after `energy`.

## 2026-12-10 22:32

Step 4: gated per-spirit tuning of `energy`: 5 spirits took it. Held-out seeds 201-400: payoff mean 5.997 -> 6.038, wins 15 -> 17, better 339 / worse 161 (Shadows 108 / 10, Behemoth 104 / 58, Hearth 51 / 31, Eyes Watch 72 / 56, Lure 4 / 6). **Adopted**: `SpiritProfiles.cs` regenerated. First rule since the greedy table to survive held-out seeds. Next: `costly`, gated, from this table.

## 2026-12-10 22:36

Step 4: gated per-spirit tuning of `costly`: 6 spirits took it. Held-out seeds 201-400: payoff mean 6.038 -> 6.067, better 489 / worse 302 (Lightning 104 / 55 and +0.32 rounds, Stone 113 / 57, Devouring Teeth 91 / 59, Vengeance 65 / 30, Volcano 87 / 69, Finder 29 / 32). **Adopted**; `SpiritProfiles.cs` regenerated. Overall `rules3` on held-out seeds is now 6.07 against `rules2`'s 5.28.

## 2026-12-10 22:38

Step 4: extra **`etrack`** (presence from the Energy track when offered; after `track` where a spirit has both). Against `rules3`, seeds 1-200: better 2,180 / worse 1,409, wins 49 -> 91, +0.12 rounds: the biggest single gain since `blight`. Eyes Watch 18 -> 51 wins; Heart of the Wildfire and River slightly worse. Running gated per-spirit tuning.

## 2026-12-10 22:42

Step 4: gated per-spirit tuning of `etrack`: 15 spirits took it and all 15 are better on held-out seeds 201-400. Payoff mean 6.067 -> 6.622, **wins 17 -> 53**, better 1,440 / worse 656 (Grinning Trickster +0.69 rounds, Devouring Teeth 1 -> 8 wins, Fathomless Mud 1 -> 9, Eyes Watch 13 -> 32). **Adopted.** Lesson: presence-track choice is a frequent, high-leverage decision. Next: prune extras per spirit with the same gate, starting with `track` (which still overrides `etrack`).

## 2026-12-10 22:53

Step 4: gated pruning of the older extras per spirit: only 4 removals (Devouring Teeth `major`, Finder `reclaim`, Stone `threat`, Volcano `track`); held-out payoff mean 6.622 -> 6.676, wins 53 -> 57. Adopted.

Step 8: Shroud of Silent Mist #3: Strangling Firevine threw when its origin Sands was gone by the time it asked (Shroud's Flow had moved that presence). Now skips the origin's Wilds when there is no origin (one-line guard; replayed seed finishes).

## 2026-12-10 22:58

New step 9, the engine study, from the author's direction: study growth, presence tracks, card plays and innates so the policy knows how to maximize Powers played. Built **`PowerMeter`**: per round, a card played counts 1 + cost/2 and each innate tier met counts 1; rounds 1-4 weigh 1.75 / 1.5 / 1.25 / 1. The sum, the **power score**, is now a CSV column. Checked it means something (seeds 1-200, all spirits): `random` 10.0, `rules2` 15.0, `rules3` 21.4, the same order as their results; within a spirit it correlates with the outcome at 0.29 on average. Built **`--payoff powers`** for the opening search: over rounds 1-4, searching growth, presence track, card plays and card draws, rollouts stopping after round 4. River seed 1: best line 28.25 against `rules3`'s 27.25. Next: run it for every spirit.

## 2026-12-10 23:00

Step 9: built `--engine-table` (`EngineTable.cs`), the static half of the engine study, and generated `engine-table.md` for all 37 spirits: tracks slot by slot, starting hand, energy to play the k cheapest cards, and for each innate tier the smallest sets of starting cards that reach it. 74 of 215 innate tiers can't be reached from the starting hand alone (they need track elements or new cards).

## 2026-12-10 23:12

Step 4: `mc:20:rules3` on the 96 benchmark games (same rules table as the `mc:10` run): wins 10 against 11, rounds 8.81 against 8.22, better 46 / worse 50. Twice the budget buys a little survival and nothing else. **Decision: budget is not the lever and UCT waits; improve the rules** (which also improves the search's rollouts).

## 2026-12-10 23:36

Step 9: ran the engine search for all 37 spirits x 8 seeds (rounds 1-4, beam 4). The best lines average **31.2 power points against `rules3`'s 21.5**, ahead for every spirit (+3.9 Rising Heat to +23.7 Serpent): more cards played (10.3 vs 8.8), costlier (11.6 vs 8.6), fewer minors; the track choice flips by spirit (Bringer to energy, Many Minds to card plays). Then built **`eng:<n>`** (engine decisions in rounds 1-4 by rollouts maximizing the power score, the rest `rules3`) to test whether a better engine wins games: `eng:4` against `rules3`, all spirits, seeds 1-50: power 21.5 -> 28.4, **better in 1,069 games, worse in 685, rounds +0.24, invader cards 6.05 -> 6.28, wins 31 -> 33**. The author's idea holds: maximizing powers early improves the real outcome for most spirits (Lightning, Stone and Eyes Watch are the exceptions).

Step 8: the engine search found that Starlight's "so1".."so4" growth slots were static fields shared by every Starlight in the process, and revealing "so3" assigns it an element: one game's element leaked into other games (parallel searches failed, saves replayed differently). Now built per spirit; test `StarlightTracks_Tests.EachStarlight_HasItsOwnGrowthSlots`. Two save/restore mismatches are open in `engine-bugs.md` (Many Minds #1 in the search; Towering Roots' "Destroyed Presence" option under `eng:4`, 18 games). `AgentGame.Restore`'s "saved ended" error now includes how the saved game ended.

## 2026-12-11 00:00

Fixed both save/restore mismatches open in `engine-bugs.md`; `eng:4` can now run cleanly. Both were in-memory state a save didn't keep, so a restored game played differently from the live one.

- **Towering Roots** (18 `eng:4` games): its "+1 Range from Incarna" range calculator (`HeartTree`) had no save tag, so it was saved as the default and a load took the extra range away (the live game offered "Destroyed Presence => A6", the restored copy didn't). Two more range calculators had the same gap: Breath of Darkness' `ShadowTouchedRealm_RangeCalculator` (target the Endless Dark) and Sharp Fangs/Encircle's `PackHunting`. `PackHunting` also read a `Previous` calculator it never had, so it threw whenever it targeted. Tests in `SaveLoadFixes_Tests`.
- **Many Minds #1** (the engine search): the Defend tokens kept up to date by `PresenceCountDefend` (Boon of Swarming Bedevilment, Rain and Mud) and `DefendWherePresent` (Encompassing Ward) were rebuilt as new tokens on load. The loaded Defend token then sat on the board, never updated, beside the new one: Defend 3 where the live game had 1, so a ravage that lost the live game added no blight after a load. These mods now save a reference to their token and get the same one back (older saves still load). Test `SaveLoadFixes_Tests.DefendPerPresence_KeepsFollowingPresence_AfterASaveAndLoad`.
- Found on the way (rulings list in `engine-bugs.md`): Boon of Swarming Bedevilment used the caster's presence, not the target's. That card, Encompassing Ward and Rain and Mud gave Defend in a land only once a piece next arrived or left there; they now set it everywhere when played. Test `BoonOfSwarmingBedevilment_Tests`.

All 1,943 tests pass. Plan step 9 updated: `eng:4` results and the next steps (seeds 51-200, gated per-spirit adoption, held-out check, then distilling it into cheap rules).

## 2026-12-11 00:08

Step 9, the author's energy question: added an `energyByRound` column to every CSV (per round: energy-track income, energy spent on cards, energy left, cards played / card plays allowed; `PowerMeter.EnergyByRound`). `rules3` on all spirits, seeds 1-400 splits the spirits into "no energy left, card plays unused" (Keeper, Lightning, Shadows, Thunderspeaker...) and "energy piling up, every play used" (Volcano, Stone, Downpour, Many Minds). Their tuned profiles take the opposite track to what that suggests, so I tested the flip for six of them: it loses badly (617 better / 1,585 worse). Decision: no fixed per-spirit track rule from these numbers; the timing (which track when) is what matters, which is what `eng` searches. Written up in `engine-study.md`. Started `eng:4` on all spirits, seeds 1-400, with the fixed engine (about two hours), for gated per-spirit adoption.

## 2026-12-11 06:55

Decision (author): focus on one spirit at a time until it wins more than half its solo games; River Surges in Sunlight first, then Lightning's Swift Strike. The all-spirit tuning improved results broadly but left nearly every spirit losing. Added "Current focus" to the plan. The `eng:4` 1-400 run was cut off halfway by a session end; restarted for the remaining 19 spirits, to be recorded but not pursued further for now. First-half result (18 spirits, gated on seeds 1-200, checked on 201-400): `eng:4` adopted for 11, which on held-out seeds were better in 1,287 games and worse in 608, wins 21 -> 45. Found: a stack overflow in `ReduceHealthByStrife` (Breath of Darkness, 1 game).

## 2026-12-11 07:20

River focus, first steps. Baseline `rules3`: **0 wins in 400**, every loss around round 5, almost all to Blighted Island, 0.4 fear cards a game. A replay showed plain mistakes: it draws Majors it can't afford, forgets unique cards at random, and wastes damage on Cities.

Built **`look:<n>[:<inner>[:<phases>]]`** (`LookaheadPolicy.cs`): each decision with a choice is decided by n continuations per option, played by `rules3` only until the next Invader phase is over, then scored by a hand-written board evaluation (blight, the Blight card's state, Invaders weighted by type and by whether the next Ravage will blight their land or the next Build hits it, Dahan, fear, presence, the engine). The replay trace now prints the board once a round.

River, seeds 1-100 (paired with `rules3`):

| policy | wins | rounds | fear cards | invader cards out |
|---|---|---|---|---|
| `rules3` | 0 | 5.27 | 0.41 | 6.27 |
| `look:2` | 4 | 7.01 | 1.21 | 8.02 |
| `look:4` | 5 | 7.60 | 1.62 | 8.59 |
| `look:8` | 6 | 8.40 | 2.02 | 9.43 |

Decisions from tries that lost: searching every decision, the engine's included (leaving growth, tracks and draws to `rules3` gave 1 win and 6.4 rounds); never forgetting a unique card is worse for River (better in 16, worse in 49; trading one for a Major pays), so not used; looking past two Invader phases is worse (6.4 rounds: longer `rules3` continuations add noise). More continuations help steadily; `look:8` costs about 2 minutes a game. Added a `keep` extra to the rules (never forget a unique card) for other spirits to try. Open: one `look:2` game hit "'Blight on A3 => A4' is not an offered option" (seed 77), to diagnose.

## 2026-12-11 07:35

Fixed the `look:2` River seed-77 error ("'Blight on A3 => A4' is not an offered option" in a continuation). River had drawn Weave Together the Fabric of Place; when the woven land came apart, its lands went back at the *end* of the board's land list (`Board.AddSpace`). The order of that list is the order the Invaders act in, and a restored game builds the board in the original order, so after a load the Ravage visited A1 before A3 and cascaded Blight from a different land. `board[i]` also stopped meaning the same land. A land put back now returns to its original place. Test `WeaveTogether_Tests.Unweaving_PutsTheLandsBackInTheirPlaces`; all 1,944 tests pass.

Also tried for River: giving every option the same continuation seeds (`look`, common random numbers): no measurable change (rounds 6.93 vs 7.01 at `look:2`, 7.62 vs 7.60 at `look:4`), kept as the sounder comparison. Made the evaluation's weights settable (`SELFPLAY_EVAL`) and started a sweep, each weight halved and doubled, `look:2`, River seeds 1-100.

## 2026-12-11 08:16

River lookahead: never "Done" in a "Select Fast/Slow to resolve" prompt while a card or innate is left. The seed-11 replay showed look:8 skipping River's Bounty and Wash Away after paying for them (the continuations aimed them badly, so skipping scored better). River, look:8, seeds 1-100: 8 wins, 8.4 rounds (was 5 and 8.1).

Also new evaluation terms, off by default (weights 0): lands (lands with presence), sites (sacred sites, up to 2), unreached (invaded lands beyond range 1 of all presence), hand and cards (cards in hand / owned). The same replay stacked 9 presence on A1 while a City and 2 Towns on A8, out of reach, blighted the island. First tries: lands=3,unreached=5: 8 wins but 9.4 rounds and 2.7 fear cards (longer games); adding hand=1: 2 wins, 6.4 rounds (a card in hand is worth more than playing it, so it stops playing cards).

## 2026-12-11 08:34

River look:8, seeds 1-100, coverage weights (SELFPLAY_EVAL; baseline 8 wins, 8.4 rounds, 2.0 fear cards):
- lands=3,unreached=5,sites=5: 9 wins, 9.1 rounds, 2.7 fear cards.
- lands=3,unreached=5,cards=2: 0 wins, 6.6 rounds. ("cards" counts hand + discard, and cards played this turn are in neither when the board is scored, so it punishes playing cards.)
- unreached=8: 13 wins, 9.2 rounds, 2.6 fear cards. Best so far.
- lands=3,unreached=5,fearCard=15,fear=2: 8 wins, 9.0 rounds, 3.0 fear cards.
The 13 wins: 8 at Terror Level 1 (island cleared, rounds 5-10), 4 at TL2, 1 at TL3. 5 losses had 7 fear cards (TL3, Cities left). So a new term, block: Invaders that stand between the island and a fear victory at the current Terror Level (any Invader at TL1, Towns and Cities at TL2, Cities at TL3).

Engine bug found by seed 44 (fixed, with a test): after Dream of the Untouched Land added a board to the solo game, "each board" fear cards failed looking for that board's spirit.

## 2026-12-11 08:58

River, seeds 1-100, unreached=8:
- look:16: 13 wins (look:8: 13), 9.4 rounds, 3.3 fear cards; fewer losses to blight (63), more to time (21).
- look:8 looking past two Invader phases (look:8:rules3:2): 20 wins, 8.8 rounds. Best so far. (Without the coverage term the two-phase horizon was worse; with it, it is better.)
- inner rules3+reach (new extra: presence goes where it brings most invaded lands within range 1): 13 wins, the same.

Learning the weights: SELFPLAY_FEATURES=<folder> makes each game write the evaluation's features at the start of every round with the game's result (Evaluate is now a weighted sum of LookaheadPolicy.Features; new features pool, poolFlipped and round; "cards" now counts cards in play too). SpiritIsland.SelfPlay/scripts/fit_eval.py fits a logistic model of winning (weights kept >= 0). On 300 River games (look:4, unreached=8, seeds 101-400, 23 wins, 2,553 positions) it predicts held-out games somewhat better than the base rate (log-likelihood -0.266 against -0.318). Strongest: fear cards, pieces blocking a fear victory, Towns, destroyed presence, flipped card. Blight on the island hardly counts once those are known.

## 2026-12-11 09:26

River, fitted weights (fit_eval.py on the 300 look:4 games), look:8:rules3:2: seeds 1-100: 23 wins (hand-set unreached=8: 20); held-out seeds 101-400: 70/300 = 23%. The weights hold up on unseen seeds. These 300 games were logged too; refitting on them (a better player's games) moves weight to Cities (8.5 per City), card plays, reach (unreached 4) and Towns; it predicts held-out games better (log-likelihood -0.455 against -0.593). Testing it next.

Seed 7 (a round-6 loss) replayed: River ended with 12 Energy unspent, answering "Done" to "Play power card" with playable cards, and the City at A2 stayed out of reach the whole game. New switch SELFPLAY_PLAYALL=1: no "Done" while a card is affordable. Being tested.

## 2026-12-11 09:45

River, look:8:rules3:2, seeds 1-100:
- fitted weights (first fit) + SELFPLAY_PLAYALL=1: 26 wins (without: 23).
- first fit + unreached=4: 36 wins.
- refit on the 300 games the first fit played (second fit): 45 wins, 7.8 rounds, 50 losses to blight. Weights: blight=1.932,block=0.682,build=2.548,cards=1.324,city=8.459,energy=1.416,explorer=1.629,fear=0.834,fearCard=1.458,flipped=1.805,lands=1.026,plays=4.713,pool=0.878,sites=1.136,town=3.992,unreached=3.982 (others 0).
Fitting to the games of the policy that uses the weights, and repeating, is working. Next round: the second fit with PLAYALL on seeds 101-400 (held-out check, and the data for a third fit).

## 2026-12-11 10:03

River, second fit + SELFPLAY_PLAYALL=1, look:8:rules3:2, held-out seeds 101-400: 133/300 = 44% (148 losses to Blighted Island, 12 to time, 7 River destroyed). Third fit (on these games): blight=0.589,block=1.509,build=2.894,cards=1.423,city=7.801,dahan=2.164,fear=1.421,fearCard=3.440,flipped=4.534,lands=1.500,plays=1.817,presence=0.126,ravage=1.503,sites=3.101,town=2.680,unreached=4.984; and a fit on the last two sets pooled. Both being tested on seeds 1-100. Lightning's first data run (second fit's weights, seeds 101-400) is going at the same time.

## 2026-12-11 10:32

River, look:8:rules3:2 + PLAYALL, seeds 1-100: second fit 47 wins (45 without PLAYALL), third fit 37, the two pooled 42. Refitting again did not help; the second fit stays. With 101-400 (44%): about 45% over 400 seeds.

Lightning's Swift Strike, the same policy and River's second-fit weights, seeds 101-400: 121/300 = 40% (rules3: 2/400). A fit to those games (energy weighted 14, City 15) did worse on seeds 1-100: 33 wins. River's weights on 1-100 being run for comparison.

Next for River: look:16; inner rules3+reach; a three-phase horizon.

## 2026-12-11 11:01

Same policy (look:8:rules3:2, second-fit weights, PLAYALL):
- Eyes Watch from the Trees: seeds 1-100: 97 wins; held-out 101-300: 183/200 = 92% (rules3: 21%). The third spirit is past 50%.
- Lightning's Swift Strike, seeds 1-100: 42 wins (with 101-400: about 41%).
River, seeds 1-100: look:16:rules3:2 60 wins (5 of the 100 timed out at 300 s while two batches shared the machine; counted as losses); inner rules3+reach 32 (worse).

Decision: the second-fit weights are now the evaluation's defaults, and PLAYALL is on by default (SELFPLAY_PLAYALL=0 turns it off). Checking River look:16 on seeds 101-400, and Lightning at look:16.

## 2026-12-11 11:42

River Surges in Sunlight passes 50%: look:16:rules3:2 (fitted weights, play-all), held-out seeds 101-400: 189/300 = 63% (seeds 1-100: 60%). Wins: 95 at Terror Level 2, 76 at TL1, 16 at TL3; losses: 93 Blighted Island, 11 time, 7 River destroyed. About 98 s a game (16 cores shared by 16 games). Also tried: a three-phase horizon, 22/100 (worse than two phases).
Lightning at look:16 next.

## 2026-12-11 11:52

Lightning's Swift Strike, look:16:rules3:2, seeds 1-100: 49 wins (look:8: 42), 50 losses to Blighted Island. Trying look:32.

## 2026-12-11 12:15

Lightning's Swift Strike, look:32:rules3:2 (default weights, play-all), seeds 1-100: 60 wins, 7.0 rounds, 3.5 fear cards (look:16: 49, look:8: 42). Held-out seeds 101-400 running (about 75 minutes).

## 2026-12-11 13:11

Lightning's Swift Strike passes 50%: look:32:rules3:2, held-out seeds 101-400: 185/300 = 62% (seeds 1-100: 60%). Wins: 152 at Terror Level 2, 16 at TL1, 13 at TL3; losses: 113 Blighted Island, 2 Lightning destroyed. About 163 s a game.

The goal set on 2026-12-11 (River, Lightning and one more spirit above 50% wins, solo, board A, no adversary) is met, all on held-out seeds: River 63% (look:16), Lightning 62% (look:32), Eyes Watch from the Trees 92% (look:8). One policy for all three: the two-phase lookahead with evaluation weights fitted to River's games; no spirit-specific tuning beyond the existing rules3 profiles used in the continuations. Full engine test suite: 1,945 passed.

## 2026-12-11 18:05

Author's next target: the remaining low-complexity spirits (Shadows, Vital Strength, and the Horizons spirits Devouring
Teeth, Fathomless Mud, Rising Heat, Sun Bright Whirlwind) above 50%, one at a time. A mixed six-spirit screen was started
and stopped at the author's request; Shadows first, look:8:rules3:2 on seeds 1-100 with the River-fitted weights.

## 2026-12-11 18:09

Shadows Flicker Like Flame, look:8:rules3:2, seeds 1-100: 74 wins (losses: 23 Blighted Island, 3 Shadows destroyed),
5.0 rounds. River-fitted weights unchanged. Confirming on 101-300.

## 2026-12-11 18:15

Shadows held-out (101-300), look:8:rules3:2: 142/200 = 71% (55 Blighted Island, 3 destroyed). Shadows done. Next:
Vital Strength of the Earth, look:8 on 1-100.

## 2026-12-11 18:30

Vital Strength, look:8:rules3:2, seeds 1-100: 8 wins (66 Blighted Island, mostly Terror Level 1; 26 time ran out). On
the author's suggestion, studied the spirit part by part before tuning further: docs/self-play/spirits/vital-strength.md.
A replay (seed 1) showed the policy never using it as designed: card-play track first (its first slot gains nothing),
lone presence into a land about to Ravage, Guard on a land its sacred site already defended, Rituals on 1 Dahan (2
damage, no fear), Draw of the Fruitful Earth gathering an Explorer instead of Dahan. The continuations play rules3,
which aims every power at the most Invaders, so the Draw-then-Rituals setup never pays inside them and the search can't
see it.

New rules3 extras, opt-in (no profile uses them yet): afford (card-play track only when income pays for the plays),
dahan3 (an "at least 3 Dahan" power targets such a land), defend (Defend / skip powers target the land about to Ravage
with most damage its Defend won't stop), stack (gathering Dahan into a sacred site), newsite (presence makes new sacred
sites; "site" stacked 6 presence on one land). Also LookaheadPolicy sequential halving (SELFPLAY_HALVING=1, off by
default, untested).

Side tests on seeds 1-50, stopped or partial: fearCard=5,fear=2: 5/25 wins against 3 on the same seeds; look:16: 0/7.

## 2026-12-11 18:42

Vital Strength, seeds 1-50, against plain look:8:rules3:2 (4 wins on these seeds):
- new extras in the continuations (afford, dahan3, defend, stack, newsite, gather): 3 wins. No gain alone.
- fearCard=5,fear=2 in the evaluation: 6 wins.
- the extras plus two new features (sitesAll: sacred sites uncapped; guarded: Dahan in sacred-site lands; both weight 0
  by default) at sitesAll=3,guarded=1,fearCard=5,fear=2,unreached=1: 6 wins, fear cards 2.5 -> 3.4.
Hand-set changes move it little. Next: fit the weights to Vital Strength's own games (features logged from 150 games,
seeds 101-250, with the last setting).

## 2026-12-11 19:11

Vital Strength, seeds 1-50 (plain look:8 won 4 here): weights fitted to 150 of its own games (15 wins; the fit gives
Dahan weight, River's had none, and sitesAll/guarded nothing): 5 wins. Continuations drawing Majors and gaining cards
(SELFPLAY_PROFILES override): 6; with cards=4: 6. A replay (seed 2) still ends with 12-16 energy unspent; with cards=4 it
gains 4 cards in 10 rounds instead of 1. Every hand-made change so far lands at 5-6 of 50. Added a second game to the
spirit study. Testing the horizon next (1 and 3 Invader phases).

## 2026-12-11 19:22

Vital Strength horizon, seeds 1-50, with the Majors profile and cards=4: one Invader phase 1 win, three phases 1 win
(two phases: 6). Two stays best. Vital Strength is parked at ~12% (6/50); asked the author whether to move on.

## 2026-12-11 21:35

Vital Strength parked (~12%); moved on per the author. Devouring Teeth, look:8:rules3:2 with the default weights:
seeds 1-100 89 wins; held-out 101-300 104/108 when paused (96%). Fathomless Mud, seeds 1-100: 38/43 when paused (88%).
Runs stopped at the author's request ("pause"); rest: Mud's held-out check, Rising Heat, Sun Bright Whirlwind, then
back to Vital Strength.

## 2026-12-11 21:53

First expert-iteration step: does a non-linear evaluation explain wins better than the linear one? Pure-Python comparison
(scratch script; no numpy here) on the logged features, 4-fold cross-validation grouped by game:
- Vital Strength (150 games): logistic best in every fold (held-out AUC 0.68-0.75); a one-layer MLP and boosted depth-2
  trees overfit (train loss well below, held-out above).
- River (900 games, 7,192 positions): a tie. Held-out AUC logistic 0.76-0.81, MLP(4) 0.77-0.81, boosted 0.75-0.81.
With these ~25 whole-board totals, non-linearity adds nothing; the limit is the features (no positions: which land has
the Dahan, the Defend, the Invaders), not the model. Next for the evaluation: per-land features, then more games.

## 2026-12-11 22:08

Fathomless Mud held-out (101-300), look:8:rules3:2, default weights: 164/200 = 82% (36 Blighted Island). Done.
Search cost: SELFPLAY_PROFILE=1 (River seed 3, look:8): 7,440 continuations, ~70 s; playing them ~88% (the engine: the
inner policy is ~2%), restoring ~10%, scoring <1%; 222,725 checkpoint saves inside continuations took 12 s. Continuations
now keep no checkpoints (SoloGame.KeepCheckpoints): same decisions; the speed-up to be measured on an idle machine.

## 2026-12-11 22:09

Rising Heat of Stone and Sand, look:8:rules3:2, seeds 1-100: 67 wins (30 Blighted Island, 2 destroyed, 1 time ran
out). Held-out check queued after a feature-recording run (River 401-600, Vital Strength 251-400, with land snapshots).

## 2026-12-11 22:17

Sun Bright Whirlwind, look:8:rules3:2, seeds 1-100: 40 wins (48 Blighted Island, 9 time ran out, 3 destroyed). Trying
look:16 (Lightning went 42 -> 49 -> 60 with more rollouts). SELFPLAY_DECISIONS added (searched decisions with state,
option scores and choice); recording River 401-600 and Vital Strength 251-400 with features, land snapshots and
decisions.

## 2026-12-11 22:20

Expert iteration step 2, first look: a per-prompt-kind conditional logit over option features (the named land's pieces,
Defend, Ravage/Build match, reach; the moved piece; card cost; growth parts) trained to copy the search's choices
(scratch policyfit.py). On the first 22 recorded River games (look:8): held-out agreement with the search 37% (random
30%, the most-invaders rule 32%); regret against the search's best option 60 score points a decision (random 66). Too
little data yet, and the search's own labels are noisy (8 rollouts; game-ending rollouts score +-1000). To revisit on the
200 games being recorded.
Sun Bright Whirlwind: study written (spirits/sun-bright-whirlwind.md). One fix from a replay: the search could stop a
damage-dealing choice with damage left ("Done"); offered damage to Invaders is now always dealt.

## 2026-12-11 22:42

Sun Bright Whirlwind look:16:rules3:2, seeds 1-100: 50 wins (look:8: 40). Running look:32 with the damage rule.
Recording run (look:8, default weights): River 401-600 96/200 = 48%; Vital Strength 251-400 10/150 = 7%.
Position-aware features (scratch landfeat.py: undefended Ravage damage, Dahan counterattack, Invaders in and out of reach,
coming Town/City builds, presence about to be lost, Dahan in sacred sites), 4-fold cross-validated logistic: River
logloss 0.5461 -> 0.5464 (none), Vital Strength 0.1891 -> 0.1864 (slight). Predicting the win from the board has a
ceiling: much of the outcome is in cards not yet seen.
Learned policy on all 200 River games (22,946 searched decisions): held-out agreement with the search 37% (random 30%,
most-invaders rule 33%); regret 49.6 score points a decision against the search's best (random 64.6): a quarter of the
way from random to the search. No better than the rules on aiming and pushing; not yet worth putting in the
continuations. Next for it: option features that say what the option does (the card's effect on that land), and labels
less noisy than 8 rollouts.

## 2026-12-11 22:57

Rising Heat held-out (101-300), look:8:rules3:2: 137/200 = 69% (59 Blighted Island). Done.
Sun Bright Whirlwind look:8 with the damage rule: 43/100 (40 before). Vital Strength with play-all off (seeds 1-32): 3
wins, the same as with it.
The score of a game-ending continuation: +-1000 is 40-60 standard deviations of ordinary board scores (sd 16-24, about
-80..+20), so one lost continuation in 8 outweighs everything else. Testing SELFPLAY_TERMINAL=100: River look:8 seeds
1-59 so far 34 wins against 29 at 1000. Sun Bright look:16 with it running.

## 2026-12-11 23:00

River look:8 with SELFPLAY_TERMINAL=100, seeds 1-100: 53 wins (47 at 1000). Confirming on 101-300 (44% before);
Vital Strength with it on 1-50.

## 2026-12-11 23:21

SELFPLAY_TERMINAL=100 (a game-ending continuation scores +-100 instead of +-1000):
- Sun Bright Whirlwind look:16, seeds 1-100: 70 wins (50 at 1000; on the first 56 seeds 42 against 29). The biggest
  single gain since the fitted weights. look:32 at 1000 was 53/75 when stopped (cheaper to use t100 at 16). Confirming
  on 101-300.
- River look:8 held-out so far 91/177 against 87 on the same seeds at 1000 (1-100: 53 against 47): small.
- Vital Strength look:8 seeds 1-50: 5 wins (4).

## 2026-12-11 23:23

River look:8, SELFPLAY_TERMINAL=100, held-out 101-300: 102/200 against 96 on the same seeds at 1000 (+3 points; 1-100:
+6). Small but on both seed sets. Checking Lightning look:16 with it (49/100 at 1000) before making it the default;
three-phase horizons with it queued (River 1-100, Vital Strength 1-50).

## 2026-12-11 23:34

Lightning look:16 with terminal=100, seeds 1-45 so far: 29 wins against 25 at look:16 and 27 at look:32 (1000). Made
100 the default (all earlier numbers in this log are at 1000). Three-phase horizons are still bad with it (River 11/30,
Vital Strength 1/28; stopped). Sun Bright held-out so far 55/83.

## 2026-12-11 23:44

Lightning look:16 terminal=100, all of 1-100: 53 (49 at 1000; look:32 at 1000: 60): the early lead was luck; Lightning
still wants look:32. Vital Strength, its extras + spirit weights (vs-prof, sitesAll=3,guarded=1,fearCard=5,fear=2,
unreached=1,cards=4) at terminal=100, seeds 1-50: 9 wins (6 at 1000; plain 4). Its best yet; trying look:16.

## 2026-12-11 23:50

Sun Bright Whirlwind held-out (101-300), look:16:rules3:2, terminal=100, damage rule: 123/200 = 62% (55 Blighted
Island, 18 time ran out, 4 destroyed). Done. Of the low-complexity spirits only Vital Strength is left.

## 2026-12-11 23:51

Vital Strength at its best setting (extras + spirit weights, terminal=100), seeds 1-50: terminal=30 also 9 wins; look:16
0 of the first 16 (look:8 2 on those): for Vital Strength more search makes it worse (as before, 0/9 at look:16), so the
evaluation itself points the wrong way for it, and optimizing it harder loses more. Fitting the weights a second round,
on 150 games (seeds 101-250) of this setting, as River's second fit did.

## 2026-12-12 00:02

Vital Strength, 150 games (101-250) at its best setting: 22 wins (15%). Fit on them (held-out ll -0.360 against -0.468
for the base rate): fearCard 4.3, flipped 8.6, sites 5.6, cards 4.1, build 2.7, ravage 2.0, energy 1.8, Dahan 0.
Testing it on 1-50.

## 2026-12-12 00:08

Vital Strength with the second fit's weights, seeds 1-50: 5 wins (9 with the setting it was fitted on). Fitting to
predict the win finds what goes with winning, not what to aim for. Vital Strength parked again at its best, 18% (9/50:
extras, spirit weights, terminal 100).
Speed, idle machine, River seed 3 look:8: 52.7 s a game with checkpoints in continuations, 46.0 s without (13% faster,
same decisions). Testing sequential halving (same budget) on River 1-100.

## 2026-12-12 00:15

Sequential halving (SELFPLAY_HALVING=1, same budget as look:8), River seeds 1-100: 60 wins against 53 without (what
look:16 gave at terminal 1000, at half its cost). Confirming on 101-300 (102/200 without).

## 2026-12-12 00:24

Sequential halving, River look:8 held-out (101-300): 110/200 against 102 without. A gain on both seed sets. Checking
Lightning look:16 with it (53/100 without; look:32 60) before making it the default.

## 2026-12-12 00:35

Lightning look:16 with halving, seeds 1-100: 63 wins (53 flat; flat look:32 60). Sequential halving is now the
default (SELFPLAY_HALVING=0 for flat), and decisions are recorded under it too. Confirming Lightning look:16 on
101-300; Vital Strength's best setting with halving on 1-50.

## 2026-12-12 01:06

Lightning look:16 with halving, held-out seeds 101-300: 122/200 (61%), level with flat look:32 (62% on 101-400) at half
the continuations. Vital Strength's best setting with halving: 10/50 (was 9). Three Vital Strength losses (seeds 7, 6, 3)
written out decision by decision in `reviews/` for the author to annotate.

Speed. A thread-time profile showed the continuation thread waiting more than it worked: AgentGame.GetDecision waited
20 ms for a decision before checking that the engine had ended, so every continuation that ended the game idled 20 ms.
Fixed (wait 0 ms once the engine task is complete). Also SoloGame no longer saves before each pick when it keeps no
checkpoints, and continuations are Quiet (no alerts, no option details). River look:8 seed 5: 42.7 s -> 12.5 s, with
identical decisions; tests 1945/1945. In a batch, 48 River games take 90 s on 16 workers and 85 s on 8 (the machine
has 8 physical cores): 8 workers per run from now on. River 1-48 at the new speed: 28 wins (58%), as before.

## 2026-12-12 01:22

River look:16 with halving, held-out seeds 101-300: 153/200 (76%; flat look:16 was 63% on 101-400). Losses: 34
blighted, 10 time ran out, 3 River destroyed. With the faster runner this is ~25 s a game on 8 workers.

## 2026-12-12 01:35

Expert iteration step 2, first check: is rules3 a good continuation policy? Decisions now record what the inner policy
would pick (`inner`). River look:8, 60 games, 1,745 held-out decisions: rules3 agrees with the search 33% (random 30%,
a linear model fitted to the search 39%), regret 5.03 score points (random 7.18, model 5.19). By kind, rules3 is as
bad as random at card plays (4.38 vs 4.47; most expensive first 4.33) and at "Activate Element Threshold?" (answering
No costs 14.6 points). Tried as continuation rules for River (look:8, seeds 1-100, baseline 60): most expensive card
first (`costly`) 51, always Yes at thresholds (new extra `yes`) 57. A continuation policy that copies the search more
closely did not make the search stronger here; search budget (look:16 with halving, 76%) is the lever that works.

## 2026-12-12 02:06

All 37 spirits at look:8:rules3:2, seeds 1-25 (925 games, 8 workers, ~1.5 h): 366 wins (40%); 13 spirits at 50% or more.
Table in `all-spirits.md`. 13 games ended in errors, which led to three engine fixes (commit "Fix three ways a game
differed after a restore or alongside other games"):
- Vengeance's "Blight is also Badlands" lived on the shared Blight token, so a search's continuations (other games in
  the process) cleared it in the real game mid-action. This silently weakened Vengeance in every search run so far
  (Savage Revenge and its other damage lost the Badlands bonus). Now per action (`ActionScope.SetBonusTag`).
- Ember-Eyed: a restore during the Growth that empowers the Incarna un-empowered it (9 of 25 games errored).
- Token order on a land depended on what had been removed before (Dictionary slot reuse), and a restore changed it, so
  handlers ran in another order (Stone). CountDictionary now keeps insertion order. One test's option order changed.
New tests restore every spirit at each of 200 random decisions. Breath of Darkness's stack overflow (2 games) did not
come back after the fixes; left open in engine-bugs.md.

Also: Sun Bright look:16 with halving, held-out 101-300: 127/200 (64%; flat look:16 62%).

## 2026-12-12 02:11

The three spirits re-run after the engine fixes (look:8, seeds 1-25): Stone 8/25 (was 5), Vengeance 4/25 (was 2),
Ember-Eyed 0/25, no errors.

## 2026-12-12 02:24

More search, now that it is cheap. Lightning look:32 with halving, held-out 101-200: 72/100 (look:16 with halving on the
same seeds: 55), ~75 s a game on 8 workers. The eight weakest spirits at look:16 (seeds 1-10): 2 wins of 80 (look:8: 0 on
those seeds), so for them search budget is not the lever; their evaluation or continuation rules are (as Vital Strength).
Fractured Days' Visions of a Shifting Future threw on the last Invader card (2 games at look:16); fixed, with a test.

## 2026-12-12 02:57

Expert iteration step 1 on broad data: evaluation weights fitted (fit_eval.py) to the 925-game all-spirit run, tested on
held-out seeds 26-40 for all 37 spirits (555 games each): 194 wins against 216 for the River-fitted defaults (paired: 66
better, 88 worse). Defaults kept. Second time a win-predicting fit makes the search worse (Vital Strength was the first):
predicting the result from a position is not the same as ranking moves. A next try would fit to the search's own
values (the option means in the decisions records) rather than to game results. The default on 26-40: 216/555 (39%),
as on 1-25.

## 2026-12-12 03:17

look:32 with halving, held-out: River 101-200 86/100 (look:16 with halving 80 on those seeds); Lightning 201-300 67/100
(look:16: 67), so Lightning 101-300 139/200 (70%; look:16 61%). For the spirits the evaluation suits, search budget keeps
paying; River's losses at look:32 are 8 blighted, 3 destroyed, 3 time.

## 2026-12-12 04:28

All 37 spirits at look:16 (halving) on held-out seeds 26-40: 252/555 (45%) against 216 at look:8. 18 spirits gain, 7 lose
(Volcano 7 -> 1, Sun Bright 8 -> 6, Ocean 14 -> 12); the weakest ten stay at 0-2 of 15 either way. Table in all-spirits.md.

Engine fixes from these runs: Terror Stalks the Land recursed to a stack overflow (Breath of Darkness, 7 games), and a
move whose piece arrived already destroyed left it half-moved; Utter a Curse of Dread and Bone had no adjacent land to
damage; DestroyNOfClass ran out of pieces; Downpour's Water Nourishes Life's Growth destroyed a presence that wasn't
there; Peace of the Nighttime Sky looked for itself after it was forgotten. Rulings are listed in engine-bugs.md.
Serpent's memory cap: 2.25 GB peak on seed 36 was server GC's per-core heaps; workers now use workstation GC
(1.4 GB, same speed), and seeds 36-40 at look:16 finish (3/5 wins).

## 2026-12-12 04:51

Thunderspeaker (1/25 in the all-spirit run) studied and parked: spirits/thunderspeaker.md. Its income stays at 1 energy,
so it plays one card a turn and never again Manifestation of Power and Glory; 14 variants (continuation rules, weights,
look:16, two new features `bank` and `armed`, weight 0 by default) all win 1-4 of 25.

## 2026-12-12 05:05

Downpour (0/25): its special rule Pour Down Power was offered in Growth whenever it had 2 Water, ahead of the growth
groups, and a pick there used a charge. Fixed (Fast/Slow only, with a test). look:8 seeds 1-25 after it: still 0 wins,
but 7.6 rounds (was 6.5) and 3.0 fear cards (was 1.4); with the new `elements` feature (elements a turn from the tracks)
at 1: 2 wins. A scan of every spirit's Growth picks (rules3, seeds 1-3) found no other non-growth action offered there.
Thunderspeaker and Downpour also tried with a 1- and 3-phase horizon (0-1 wins of 25): horizon is not their problem.

## 2026-12-12 05:31

Engine sweeps on the current build: rules3 on all 37 spirits, seeds 1-200 (7,400 games, 25 s), random seeds 1-1000
(37,000 games) and look:4 seeds 41-60 (740 games, 12.5 min; 191 wins, 26%): no errors, crashes or timeouts.

`elements` (elements a turn from the presence tracks) at weight 1: the 12 weakest spirits at look:8, seeds 26-40, 10 -> 16
wins of 180 (9 games better, 3 worse); but all 37 at look:4, seeds 41-60, 191 -> 171 of 740 (32 better, 52 worse; the
weak ones no better there). Left at 0. Starlight (`costly`+`major`) and Dances (`costly`) in the continuations: 0/25 each.
Thunderspeaker seed 2 written out for expert review (reviews/thunderspeaker-seed2.md).

## 2026-12-12 05:52

Expert iteration, the evaluation fitted to the search's own values instead of game results (scripts/fit_values.py: the
chosen option's mean regressed on the features at the decision; 35,835 decisions of all 37 spirits at look:8, seeds
61-70, 370 games, 150 wins). Held-out R^2 0.58 pooled (per spirit, 10 games each, too little). As the evaluation for
every spirit, look:4 seeds 41-60: 164 wins against 191 (74 games better, 101 worse), with large swings both ways
(Lightning 9 -> 1, Towering Roots 10 -> 3; Many Minds 1 -> 6, Wounded Waters 0 -> 5). Re-checked the five that gained on
seeds 81-100: only Wounded Waters (3 -> 9) and Keeper (3 -> 6) held; Wounded Waters at look:8 seeds 1-25: 6 -> 9.
Wounded Waters, 12 -> 23 wins over the three sets, now uses these weights ("vf1"): new per-spirit weights in
LookaheadPolicy.SpiritWeights (SELFPLAY_SPIRIT_WEIGHTS=0 turns them off). The swings say the right evaluation differs by
spirit; a fit per spirit needs ~100+ recorded games each.

## 2026-12-12 05:59

Two more checks of the values-fitted evaluation. Keeper at look:8 seeds 1-25: 14 -> 8 with the pooled fit (its look:4 gain
did not carry over; stays on the defaults). Thunderspeaker fitted on its own: 100 recorded games (seeds 101-200, 8 wins),
held-out R^2 0.56; on seeds 1-50, 4 -> 1 wins. Fitting the evaluation, to results or to the search's values, has now
failed for every spirit tried except Wounded Waters; the weak spirits' losses aren't in what the features can see.

## 2026-12-12 09:40

A human win with Vital Strength of the Earth (web game, seed 100, Terror Level 2 in round 10) reviewed from its save:
reviews/vital-strength-human-seed100.md. The policy loses the same seed in round 6. The win came from a two-round growth
cycle (presence into a new land, then G2 there: Defend 3 and a card), Dahan moved into the defended lands, and Stillness
on the worst Builds, with one Major never repeated. The save didn't say which cards were played or what destroyed
pieces, so two logging changes followed: the engine now logs pieces destroyed, removed or abducted from a land
(875fdbe9, engine-only, for main), and the web keeps each prompt and choice in the saved log (bbf26ff6).

## 2026-12-12 10:10

Vital Strength, the author's growth cycle as a rule: new extra `cycle` (while a land has exactly 1 presence, the growth
group placing presence at range 0 - G2, a card and a sacred site there; otherwise not that group). New switch
SELFPLAY_RULE_PROMPTS (regex): prompts the inner policy decides in the real game, unsearched. Best setting (vs-prof +
its weights), seeds 1-50: baseline 8 (10 before; noise), +cycle in continuations only 9 (fewer Blighted Island, 23 vs 29,
more time ran out, 18 vs 13), +cycle with growth left to the rules **14**, growth and presence placement both left to
the rules 7. rules3 alone, 200 seeds: 0 and 1 wins. Confirming growth-by-cycle on 51-150.

## 2026-12-12 10:16

Vital Strength, growth by the cycle rule confirmed on seeds 51-150: 18 wins against 10 (17 seeds won only with it, 9
only without); over 1-150, 32 against 18. Time-ran-out losses 28 -> 18. Made Vital Strength's default: its hand-tuned
extras + cycle in SpiritProfiles, its weights in SpiritWeights, and growth decided by the rules (new
LookaheadPolicy.SpiritRulePrompts; SELFPLAY_RULE_PROMPTS overrides, "-" for none). Plain look:8:rules3:2 reproduces
the test games exactly.

## 2026-12-12 10:21

Vital Strength with the new default, seeds 1-50: look:16 18 wins (look:8 14): more search now helps (before the cycle
rule it hurt: 0 of 16). Adding the "reclaim" extra: 15 (noise, not kept). Confirming look:16 on 51-150; look:32 on 1-50.

## 2026-12-12 10:31

Vital Strength, default setting, more search: look:16 on 51-150 38% (look:8 18%); look:32 on 1-50 27/50 (54%),
losses now mostly time running out (14 Time, 9 Blighted Island). Confirming look:32 on 51-150; look:64 on 1-50.

## 2026-12-12 10:52

Vital Strength, default setting: look:32 on 51-150 50/100 (98 s a game); look:64 on 1-50 34/50 (68%, 187 s a game).
The 50% target is reached at look:32. Confirming look:64 on 51-150.

## 2026-12-12 11:16

Vital Strength look:64 on held-out 51-150: 64/100 (64%; 21 time ran out, 15 Blighted Island). Above 50% held out: the
low-complexity list is done. The lever was a plan from the author's win (growth by the cycle rule); with it, more
search helps (look:8 18% -> look:64 64%) where before it hurt.

## 2026-12-12 11:23

Thunderspeaker, two plan rules for the continuations (look:8, seeds 1-50): base 4 wins, +dahandmg (Manifestation
where Dahan x presence damage, capped by the Invaders' health, is largest) 5, +dahandmg+dahanstack (presence onto
Dahan, then onto its own presence) 3. Noise; still parked. Its losses are Blighted Island around round 7: it doesn't
last long enough for its damage to matter.

## 2026-12-12 11:41

The 14 weakest spirits at look:32, seeds 26-40 (against look:16 on the same seeds): Stone 11/15 (4), Wounded Waters
11/15 (3), Volcano 10/15 (1), Heart of the Wildfire 6/15 (3), Vengeance 3, Shifting Memory 3, Downpour 2, Serpent 2,
Ember-Eyed 1, Thunderspeaker, Dances, Finder, Fractured Days, Starlight 0. So for some "weak" spirits budget is the
lever after all. Two engine errors (Wounded Waters seed 40: RestoreFromJson "more than one element"; Finder seed 30:
ActionScope disposed out of order, SI01), being reproduced; Serpent 7 games over the 2 GB worker cap. Confirming the
four gainers at look:32 on 101-130.

## 2026-12-12 11:56

Two engine bugs from the look:32 sweep, fixed in their own commits (for main):
- f850126c Unearth a Beast of Wrathful Stone played on a land that already had its trigger: restoring the save failed
  ("more than one element"). The post-Invader-phase entry now names which of the land's triggers it is (Wounded Waters
  seed 40).
- 8d83a834 An end-of-action step that ends the game (Finder's Responsibilities to the Dead destroying its last presence,
  after a Slow card resolved during Fast) left the inner action's scope current, so "Error SI01" hid the loss. The
  scope now always hands back (Finder seed 30). Found with a new runner hook, SELFPLAY_DUMP_AT=<decision>,<file>, which
  saves the checkpoint at a decision.
The four gainers at look:32 on held-out seeds 101-130: Volcano 18/30 (60%), Wounded Waters 17/30 (57%), Heart of the
Wildfire 16/30 (53%), Stone 15/30 (50%). For these, look:32 alone takes them to about half.

## 2026-12-12 12:39

The ten weakest at look:64 (seeds 26-40): Downpour 5/15, Vengeance 5, Serpent 5 (of 10 finished), Finder 4,
Thunderspeaker 2, Dances 2, Fractured Days 2, Shifting Memory 2, Starlight 0, Ember-Eyed 0. Budget alone won't carry
these; they need plans. Two more engine fixes, each its own commit (for main):
- ba634721 Visions of a Shifting Future read the top Invader card of an empty deck (Fractured Days seed 35).
- d0dab064 Serpent: the card-play track's Earth stand-in was static, so every Serpent game stayed alive through its
  event: a look:64 worker passed 4 GB in seconds (now ~100 MB). And its Earth slot was compared with a new Track, so the
  shared-slot rule never applied (ruling note in engine-bugs.md). Found with SELFPLAY_TRACE_ROLLOUTS=1 (new: each
  continuation's option and picks to stderr), which showed 13,653 short continuations in 25 s, not one endless one.

## 2026-12-12 13:34

Serpent after the leak fix, look:32 seeds 26-40: 6/15 (2 before), one 40-minute timeout (seed 29). That was a third
engine bug, fixed in its own commit (a4eb7f0c, for main): Retreat (Terror Level 3) pushing "any number" of
Explorers/Towns into a land with Confounding Mists, which pushes each arrival on: the "any number" quota never
counts down, so the same pieces bounced between the two lands for ever. "Any number" is now the pieces in the land at
the start. Seed 29 now plays out in 41 s.

## 2026-12-12 13:43

Serpent after its three fixes, look:64: seeds 26-40 9/15, held-out 101-130 14/30 (47%; 14 Blighted Island, 2 Serpent
destroyed). About half overall (23/45), from 2/15 before the fixes: Serpent's weak results were mostly the engine.

## 2026-12-12 13:44

Loss reviews for the author, look:64 (the best budget): reviews/downpour-seed26.md, dances-seed26.md,
starlight-seed27.md, ember-eyed-seed27.md. All four are Blighted Island by round 6-7 with 1-2 fear cards: they don't
last long enough to build their engines. An expert's notes on where they go wrong are the likeliest source of a plan
rule, as the author's Vital Strength game was.

## 2026-12-12 13:51

Regression after today's six engine fixes: random play, all 37 spirits, seeds 1-200 (7,400 games): 0 errors. look:4,
all spirits, seeds 41-60: 195 wins (191 before), 0 errors. Next: the other 23 spirits at look:32, seeds 26-40, to
complete the look:32 table.

## 2026-12-12 14:23

**Every spirit at look:32 (seeds 26-40).** Ran the 23 spirits not yet tried at look:32 (345 games, 0 engine errors);
with the 14 weak ones from earlier, all 37: 337/555 (61%) against look:16's 252 (45%) and look:8's 216 (39%); 26
spirits at 8 of 15 or more. Big gains: Many Minds 6 -> 12, Sun Bright 6 -> 12, Relentless Gaze 6 -> 11, Keeper 8 -> 13,
Sharp Fangs 9 -> 13, Vital Strength 2 -> 9 (with the growth cycle). Only Thunderspeaker drops (1 -> 0). The 0-3 group is
unchanged: Shifting Memory, Vengeance, Downpour, Ember-Eyed, Thunderspeaker, Dances, Finder, Fractured Days, Starlight.
Table in all-spirits.md.

## 2026-12-12 15:54

**Per-spirit weight tuning for the weakest spirits: noise.** One pass over the evaluation's weights (x0.5 / x2, or +1 / +3
when 0), each variant paired seed by seed against the spirit's baseline, look:8, seeds 1-25 (scratchpad tunesp.py).
Starlight: nothing beat the baseline (no wins anywhere). Dances and Fractured Days: many variants "beat" it 15-18 to 6-9,
but held out (seeds 26-50) every candidate tried was even: Dances four combined 12/11, bank=1 10/9; Fractured Days
presence=1 13/12, ravage=3 10/12; no wins. The baseline is deterministic (rerun identical), so the in-sample gains are a
single low baseline that any change reshuffles away from. Stopped after three spirits: weights are not the lever for
these spirits at look:8.

Engine fix (d529f0c8, found here): six cards that pick one of a Spirit's lands (Guardian Serpents, Traveler's Boon, Boon
of Watchful Guarding, Gift of the Untamed Wild, Starlight's Apply Damage, Fiery Vengeance) threw when the Spirit had none;
Fractured Days seed 24 put its last land in Absolute Stasis, then played Guardian Serpents.

## 2026-12-12 17:01

**The nine weakest at look:128 (seeds 26-40, 229 s a game, 0 errors).** Wins of 15 at look:32 / 64 / 128: Vengeance
3/5/7, Downpour 2/5/6, Shifting Memory 3/2/5, Thunderspeaker 0/2/3, Ember-Eyed 1/0/3, Dances 0/2/2, Finder 0/4/2,
Starlight 0/0/0, Fractured Days 0/2/0; all nine 9/22/28 of 135. Search keeps paying for Vengeance and Downpour (about
half at 128); the rest flatten near 0-3. Starlight never wins at any budget (all Blighted Island, about round 7):
something structural, next to look at.

## 2026-12-12 17:46

**Starlight's tracks never worked (engine fix 77b04cf9).** Starlight won 0 games at every budget up to look:128. Its
record showed 1 Energy and 2 card plays a turn all game, even after placing from its 2-Energy slot (seen with rule-made
placement, rules "etrack"). Cause: placing presence reveals the slot inside one part of a CompoundPresenceTrack, which
didn't pass the reveal on, so nothing Starlight's tracks give ever happened (Energy, card plays, elements, Gain 1
Energy, Pick element, new Growth). Fixing it exposed two save/restore gaps the dead slots had hidden (unlocked Growth and
picked elements not saved; two slots offered with the same text). Weight tuning and profile changes could not have
found this: every Starlight game so far played a crippled spirit.

After the fix, look:32, seeds 26-40: **6/15** (was 0), 0 errors. Energy now grows (2, then 4), but it banks a lot
(8-15 unspent by round 4); profile variants next.

## 2026-12-12 18:07

**Starlight after the track fix.** Profile variants at look:32 (seeds 26-40), against 6/15 with its profile (track,
elements, blight, pick): +major 4, +cards 1, +costly+afford 0, +major+cards 2, +major+costly+afford 1; the profile
stays. Held out, seeds 101-130: look:32 5/30 (17%), **look:64 11/30 (37%)**, 0 errors. Unlike before the fix, search
budget now pays. Its earlier rows (all-spirits.md, 0 at every budget) were a crippled spirit.

## 2026-12-12 18:15

Regression after the Starlight and no-lands fixes: random play, all 37 spirits, seeds 1-200 (7,400 games), 0 errors. The
seven engine fixes since the last push are cherry-picked onto local main (bc337c64 and the six before it); main passes
1978 engine tests and the web tests (but for the page test, which needs the built client).

## 2026-12-12 18:18

**Duplicate option texts (new SELFPLAY_DUPES=<folder>).** After Starlight's twin "Pick element" slots, a sweep for
decisions where the engine offers the same text twice (AgentGame numbers repeats " [2]"): random play, all 37 spirits,
seeds 1-300 (11,100 games). Found: growth groups with two identical actions (River, Fathomless Mud, Rising Heat,
Vengeance, Shroud, Volcano, Ocean, Thunderspeaker, Downpour), several "Resolve Slow Action" / "Repeat Card for Cost"
at once, and same-named slots on both tracks (Downpour "water energy", Devouring Teeth "fire energy", Relentless Gaze
"sun energy"). The first two are interchangeable. The slots are not (each advances a different track), but the web and
the agents number repeats by position and track options always come Energy first, so a pick maps to the same slot
after a restore. Left as is; noted.

## 2026-12-12 19:23

**All 37 spirits at look:32 on new seeds 41-55** (every fix in, Starlight working): 342/555 (62%; seeds 26-40: 61%).
15/15: Rampant Green, Breath of Darkness, Devouring Teeth, Eyes, Hearth Vigil, Shadows. Weakest: Ember-Eyed and
Fractured Days 0, Dances and Shifting Memory 1, Finder and Thunderspeaker 2, Starlight and Volcano 4, Downpour 5.
Volcano (10 on 26-40, 18/30 on 101-130) and Keeper (13 -> 6) vary a lot between seed sets.

One error, an engine bug (fix 3b5da1a4, also cherry-picked to local main): Dream of the Untouched Land placed its new
board at a random open spot but joined side 0 to side 0 whatever the spot, so a restore (which joins the sides that
touch) changed which lands were neighbours. Shifting Memory seed 44: Dream's target F3 offered live, F4/F7 after a
restore. Found by saving the checkpoint at the failing decision and comparing its options with the live ones.

## 2026-12-12 19:44

**Ember-Eyed Behemoth: an engine bug and a policy hole.** Engine (fix d5284025): Unrelenting Strides added The
Behemoth Rises to every phase, so it was forced in Init and its growth menu counted as already picked. Now it is a
choice in Growth only. Policy: the search kept rising twice per turn (the second costs energy) and never used Smash,
Stomp, and Flatten. Both policies now drop a second rise while the innate is unused. look:32: seeds 26-40 1/15 ->
11/15; held out, 101-130: 21/30.

## 2026-12-12 20:15

**Dances Up Earthquakes: plays kept for Impending.** The engine makes Impending only the card plays left after the
cards played, and the search never declined a play (PlayAll), so Dances played its cheap cards and almost never
impended the $2-3 ones its deck is built around (round 5 at the earliest). New "impend" rule: keep the last play while
the hand holds a card costing 2+, impend the costliest, put all the energy it can onto it. look:32, seeds 26-40 (0
before): rule with the search deciding 4/15; the rules also deciding Make Impending and its energy 3/15; and card plays
too 6/15. Held out, seeds 101-130: baseline 3/30, rule searched 5/30, rules deciding all three 13/30 (fear cards a game
1.6 -> 3.4). Adopted (Dances' profile and LookaheadPolicy.SpiritRulePrompts); default build 7/15 on 26-40.

## 2026-12-12 22:25

**Placing a presence moved from the board.** Shifting Memory (seed 50) spent two growths moving a presence A7 -> A4
(Place Presence lets one come from the board) and had no Energy till round 4. New filter in both policies: while a
presence can come off a track, the options moving one from the board are dropped (SELFPLAY_KEEP_BOARD_PLACE=1 keeps
them). All 37 spirits, look:32, seeds 41-55, same build: 361 with them kept, **391/555 (70%)** without (78 games won
only with the filter, 48 only without). Lure, Sun Bright and Starlight looked worse there (-4, -4, -3), so they went
into a held-out check with the three biggest gainers, seeds 101-130: Lure 23 -> 25, Sun Bright 22 -> 28, Starlight
5 -> 13, Stone 15 -> 21, Wounded Waters 17 -> 27, Volcano 18 -> 25 (100 -> 139 of 180). Kept for every spirit.
Shifting Memory itself: 3/15 on 26-40 either way (its Energy comes from Gain 9 Energy, not the track).

Against the earlier 342/555 on these seeds (all-spirits.md, new column): Ember-Eyed 0 -> 12, Dances 1 -> 9, Stone and
Wounded Waters 6 -> 14, Volcano 4 -> 9, Finder 2 -> 6. Still low: Starlight 1 (13/30 held out), Thunderspeaker and
Fractured Days 2, Shifting Memory 3.

## 2026-12-12 22:47

Correction to the Dances entry: SELFPLAY_PROFILES takes "base+extra+...", and its first word is dropped, so the
variants there ran without "site". The adopted profile has it. Default build (with the board-placement filter too),
look:32, seeds 101-130: **21/30** (baseline 3/30).

Shifting Memory profile variants, look:32, seeds 26-40 (current profile 3/15): +energy 3, +energy+costly 5, minor for
major +energy 6, etrack for track 2. Held out, 101-130: current 3/30, minor+energy 4, energy+costly 6. Too small to
adopt; left as is. Its losses aren't a missing rule of these kinds.

## 2026-12-12 23:07

**Thunderspeaker: majors it couldn't pay for.** Seed 43: from round 3 it took Reclaim All + two Gain Power Card each
growth, drew two majors ($4-9) each time and forgot a card for each (often the major just drawn), on $1 a turn (the
"track" rule always took card plays), playing only Words of Warning. New extra "majorif": a major only when Energy plus
income reach 4. look:32, seeds 26-40 (current profile 5/15, up from 0 with the board-placement filter): majorif 5,
minor 5, etrack 2, etrack+majorif 2, afford+majorif 8. Held out, 101-130: current 6/30, afford+major 19/30,
**afford+majorif 27/30**. Adopted: Thunderspeaker = afford, reclaim, blight, pick, majorif.

## 2026-12-13 00:48

**"afford" for the other weak spirits** (track -> afford, or afford added; major -> majorif), look:32, seeds 101-130,
current -> variant: Vengeance 11 -> 20 (+9 -0), Keeper 22 -> 25, Bringer 24 -> 25, Shifting Memory 3 -> 5,
Fractured Days 0 -> 1, Volcano 25 -> 23, Serpent 15 -> 13, Finder 6 -> 4, Starlight 13 -> 9, Downpour 13 -> 9, Heart of
the Wildfire 14 -> 3. Only Vengeance checked on new seeds 131-160: 12 -> 14 (+5 -3). Adopted for Vengeance (60 games:
+14 -3, though half of that is the seeds it was picked on).

Tried and dropped: no "Play N extra Cards this turn" growth while the hand's payable cards don't fill the plays
(Fractured Days took it twice with 2 cards and $1). Seeds 101-130, the six spirits that have it: Rampant Green 28 -> 29,
Finder 6 -> 8, Fractured Days 0 -> 1, Starlight 13 -> 7, Stone 21 -> 21, Volcano 25 -> 27 (+10 -10). Fractured Days is
still 0-1 of 30 at look:32; its losses are something else.

## 2026-12-13 02:33

**Finder: two engine bugs, no profile gain.** Finder (6/30 on seeds 101-130) ends turns with $5-15 and plays 1 card.
Its "+1 Card PLay" slot wasn't seen as a card-play slot by "track" and "afford" (they matched "cardplay"); now it is.
look:32, seeds 101-130: current 6, +track 9, +afford 6, +major 5, +track+major 4. Left as is.

The major variants hit two engine bugs, fixed in their own commits and cherry-picked to local main:
- 0189c626 (main 9521aa98): a restore merged two gateways sharing a land (the reader reused any gateway on its "from"
  land), and Finder, which saved only its gateway's "from" land, threw on finding two there (seed 128). Both ends now.
- 29cb9e5f (main 731861b8): Sweep Into the Sea pushed "while the land has an Explorer or Town", and
  Bargain of Coursing Paths' mark on the land it pushed into sent each piece back without asking: it never ended
  (seed 118, a continuation's hang at the first decision; found with SELFPLAY_TRACE_ROLLOUTS). It now pushes the
  pieces there when it resolves, once each.

## 2026-12-13 03:49

All spirits at look:32 on fresh seeds 56-70 (build with the Finder, Sweep, board-placement and afford/majorif changes):
**407/555 (73%)**, against 391/555 on 41-55. Low: Fractured Days 1, Shifting Memory 1, Finder 3, Starlight 4, Vital
Strength 5. Column added to all-spirits.md.

The one error (Ocean seed 62, a rollout's "'A4' is not an offered option") was an engine bug: Weave Together the Fabric
of Place joining the Ocean to A1 made A4 coastal (right while woven), but nothing cleared it after the unweave, so the
live game offered A4 to Grasping Tide (coastal only) and a restored game didn't. Fixed in 2d9da476 (main 9e3e7fed):
`Disconnect` recomputes its neighbors' coastal flag when an Ocean leaves. Seed 62 is now a win (round 8).

## 2026-12-13 04:11

Vital Strength with the board-placement filter off (SELFPLAY_KEEP_BOARD_PLACE=1), seeds 101-130: 13/30 against 16 with
it. The filter stays.

Shifting Memory, read from a loss (seed 57): it takes a $6 major in round 1, never grows Energy (track 0), and plays only
its three $0 cards all game; "Gain 9 Energy" is never chosen, since saving up pays off past the search's horizon. New
extra `bank`: in Growth, when a card in hand costs more than Energy and income but no more than that plus the growth
gaining most Energy, take that growth; LookaheadPolicy follows the rule then, and searches growth otherwise.
Seeds 101-130: base 3, bank 7, bank only for cards $3+ 6, that with costly 4. Seeds 131-160: base 7, bank 12 (19 against
10 of 60). Adopted for Shifting Memory. It still often ends a round with $6-10 unspent: more plays, not more energy, is
its next limit.

## 2026-12-13 05:09

`bank` on the other weak spirits, seeds 101-130 (base -> bank): Downpour 13 -> 13, Finder 6 -> 5, Fractured Days 0 -> 0,
Heart 14 -> 21, Keeper 22 -> 20, Serpent 15 -> 22, Starlight 13 -> 5. On 131-160: Heart 12 -> 18, Serpent 19 -> 16.
Adopted for Heart (39 against 26 of 60); Serpent (38 against 34) left as it was.

The base run's one error (Finder seed 117, KeyNotFoundException in Seek Safety) was an engine bug, with a second one
beside it: Terror Level 1 pushed a second Explorer anywhere (a filtered push was added in 2024 without removing the old
one), and the town/city counts came from a table a neighbor could be missing from. Fixed in 1a343fd7 (main 63252d53);
seed 117 now finishes (win, round 7).

## 2026-12-13 05:49

`bank` on nine middling spirits, seeds 101-130 (base -> bank): Bringer 24 -> 24, Lightning 23 -> 22, Lure 25 -> 26,
Many Minds 24 -> 16, Shroud 22 -> 22, Thunderspeaker 27 -> 18, Vengeance 20 -> 7, Volcano 24 -> 13, Wandering Voice
28 -> 17 (217 -> 165). Spirits that already grow Energy lose tempo saving up; it helps only those with no Energy
income to speak of (Shifting Memory, Heart). Not adopted for these.

## 2026-12-13 06:04

Starlight, from a loss (seed 102): Energy piles up ($10 by round 4, $19 by round 6) with only $0-1 cards to spend it on;
it gains no Power Card by growth in rounds 1-5, having picked Reclaim over "Gain Power Card / Move 1" at its first
unlocked option. Tried on seeds 101-130 (base 13): majorif 7, major+costly 8; a rule picking the unlocked growth that
gains a card, else an extra play: 9 with the rule deciding, 12 in rollouts only. None adopted (code not kept).
Starlight's 13/30 stays; what the search does with its unlocks is no worse than these plans.

## 2026-12-13 06:16

Finder, seeds 101-130 (base 6): +track+reclaim 5, +track+minor 6. Parked again; its losses are mostly blight, a few
time-runs-out and two with Finder destroyed.

## 2026-12-13 07:04

All spirits at look:32 on fresh seeds 71-85: **405/555 (73%)**, 0 errors (56-70: 407). Shifting Memory 1/15 even with
`bank` (its gain on 101-160 doesn't show here), Heart 13/15. Column added to all-spirits.md.

## 2026-12-13 07:05

Shifting Memory with `bank`, a loss read (seed 101): Gain 9 Energy in round 1, then only one play a round of $0-1 cards;
it discards the Tsunami it draws and reclaims it next round, but blight ends the game in round 5. Its plays, not its
Energy, are short. Three of the four low spirits (Shifting Memory, Fractured Days, Finder) are built to help other
spirits (elements and energy given away, Time, paths for others' pieces): the plan's known false negative for solo
("Solo under-rates support spirits"). Their solo win rate is not a measure of the policy alone.

## 2026-12-13 20:07

Vital Strength, a second human win read (board C seed 300, round 7; reviews/vital-strength-human-c300.md): energy track
first, two Majors (Vanish Softly Away used Slow on the land that had just built a City, twice; Forests of Living
Obsidian), Draw of the Fruitful Earth (repeated by Gift of Strength) to stack 3 Dahan for Rituals of Destruction. The
policy on the same setup takes three Minors in rounds 1-3, its first Major in round 6, and loses in round 11.
Major/minor by the rules instead of the search (seeds 101-130, current 16): always major 11, majorif 13. Not adopted.

## 2026-12-13 20:26

Vital Strength, the author's card rule (from the board C seed 300 win): draw a Major only once a card worth losing has
been played, and forget from the discard pile rather than the hand (the hand is what's left before the next Reclaim).
As extras `majordiscard` (a Major when the discard pile holds a card costing $2+; Draw of the Fruitful Earth, $1, is
kept) and `forgetdiscard`, with the rules deciding growth, draw type and forget. Any discard card: 15/30 (seeds
101-130, current 16); $2+ only: 18/30, then 13 against 16 on 131-160 (31 against 32 of 60). Searched instead of ruled:
12/30. Not adopted (code not kept).

## 2026-12-13 20:32

The author's correction to the rule above: what makes a card worth losing is what it does, not its cost (A Year of
Perfect Stillness only stalls; Draw of the Fruitful Earth stops two newly explored lands and sets up Rituals). Tried as
`expendable`: a Major only when the discard pile holds a Minor or a listed card (Vital Strength: Year), and that card
forgotten, discard pile before hand. Seeds 101-160: 26/60 against 32. Not adopted (code not kept). Three versions of
"take the Major when there is a card to lose" all lose to the search's own choice; the policy can't yet use a Major
the way the author's games do (Vanish on the land just built, Draw then Rituals), so getting Majors sooner doesn't help.

France level 6 hangs at game creation (found by a random run over adversaries): Persistent Explorers adds an Explorer
after every Explore card, the land is a player's choice, and setup runs the first Explore with a blocking wait, so the
choice is never answered. Every front end is affected. Waiting on the author's choice of fix (move the setup Explore
into the engine's async flow, or pick automatically during setup).

## 2026-12-13 21:05

France level 6 hang fixed, as the author chose: during setup's Explore, Persistent Explorers puts its Explorer in the
lowest-numbered land without one on each board, with no prompt; later Explores still ask. a79ec9a4 (main 20f097f5).
740 random games at France 6: 0 errors. Random play over every adversary and level (seeds 1-3) and boards B-F
(seeds 1-20): 0 errors.

## 2026-12-23 12:53

Direction change, at the author's request: per-spirit rules defeat the point of expert iteration and cannot judge a
spirit nobody has played. New plan: describe the board and every option by what they do (docs/self-play/features.md,
written from an interview with the author, reviewed). No new per-spirit rules while it runs; the existing ones stay as
the baseline and the teacher.
Step 2 done: `LandFeatures` (SelfPlay) gives, per land, the Ravage, Build and Explore due, damage and Defend and the
gap, Dahan left after the Ravage, steps to my presence, blight, whether this Ravage adds blight or cascades, coastal
and stoppable (an interior land whose Explores die with its feeding Towns and Cities); and for the game, blight left,
flipped, Terror Level, blight taken against the allowance. Written under SELFPLAY_FEATURES as `lf` (additive; `f` and
`lands` unchanged). 8 new tests; a River game's round checked by hand (A3: 2 Dahan, 3 damage, no Defend: 1 left, blight
added). Reading the engine for card effects: a card is code, not data, so effects are measured from the piece
add/remove/move events (`Tokens/Events`), the next step.

## 2026-12-23 13:05

features.md step 3 done: the measured effect of every searched option. `EffectTally` compares the board at consecutive
decisions of a continuation and counts only changes between two decisions in one round's Growth, Fast or Slow phase, so
the Invader phase never counts; no engine change (the add/remove/move events weren't needed). Per option it keeps the
mean over that option's continuations of: Invaders destroyed or moved (by class), attack-weighted Invaders that left a
land with a Ravage or Build due or an interior land (and arrived in one), Dahan added/moved/lost, Defend added, Ravage
damage cut and lands that would no longer blight, blight removed/added, presence placed, energy, cards, fear. Written
as `effects` beside each decision under SELFPLAY_DECISIONS (names in the file's first line). Only when decisions are
recorded, so normal play costs nothing. 5 new tests (41 in the SelfPlay group).
First look, River seed 1, look:4: in round 1 Wash Away shows a Ravage-land effect of 3.5 (and 1.2 Explorers and Towns
moved), River's Bounty 1.0, Boon of Vigor 0.5; the numbers separate the plays by what they do. An effect covers the
rest of the round under the continuation policy, so it includes what that policy did next; this is the open question
"measured under the search's continuation or a neutral policy", answered the first way for now.

## 2026-12-23 13:33

features.md step 4 and a first fit (step 5). River, board A, look:32:rules3:2, seeds 401-600 with SELFPLAY_DECISIONS and
SELFPLAY_FEATURES on: 185/200 wins (92.5%), 0 errors; 20 games took 2:44 and 180 took 20:26 on 7-8 workers (8-10 s a game
wall, far under the estimate of 1-2 h for 200; recording costs little). 20,469 searched decisions with measured effects
(kept in the scratchpad `riv1/dec`, not committed).
Fit (scratch effectfit.py: a listwise softmax over each decision's options, inputs the 25 measured effects plus pool,
flipped and round, copying the search's choice; split by game, a quarter held out). Held-out agreement with the search /
regret (best option's mean minus the picked one's): random 30.5% / 6.73, rules3 35.7% / 3.97, linear 47.0% / 3.76,
one hidden layer of 8: 47.5% / 3.73. On the first 20 games alone the linear model looked far better (55% / 1.81 against
rules3 39% / 3.64): small-sample noise.
Reading it: agreement is up 11 points on rules3, regret is only level with it; the hidden layer adds nothing. The linear
weights say what River does (destroy Cities, Explorers and Towns; cut the Ravage and the lands that would blight; move
Invaders out of Build lands; do not add blight), but strLeftRavage comes out negative beside the destroyed counts it is
correlated with, so single weights are not safe to read. By prompt: card plays 25% -> 46%, Growth 17% -> 35%, Slow to
resolve 41% -> 55%; presence placement stays near chance (5% -> 8%): where to put presence is not in the effects.
Caveat that matters: the effects are measured in the same continuations that produced the search's scores, so this
shows the effects describe why the search chooses what it does; it is not a player. To play without the rollouts the
effects must be predicted from the state and the option, which is the next step and the hard one.

## 2026-12-23 14:10

features.md, predicting the effects without rollouts. Decision records now also carry the land features (`lf`) and each
hand and played card's declared data (`cards`: cost, speed, range, target filter, elements); River re-collected, seeds
401-600, look:32: 185/200 again (0 errors, 21 min). Scratch predfit.py (numpy, in a venv in the scratchpad) describes each
option from what is known before any rollout (prompt kind, words of the option text with land labels and card titles
removed, the named land's features, the named card's declared data, context: 172 numbers) and fits small networks, split
by game, 4 folds. Held out, agreement with the search / regret: random 31% / 6.47, rules3 36% / 4.02; a ranker on the
MEASURED effects (needs rollouts) 48% / 3.31; that ranker on PREDICTED effects 37% / 5.02 (worse than rules3 on regret);
a ranker straight from the description 44% / 3.91.
What can be predicted (held-out R^2): cards played 0.83, presence placed 0.75, energy 0.59 (bookkeeping); Explorers
destroyed 0.34; everything about damage to lands with a Ravage or Build due only 0.1-0.25; Ravage damage cut 0.11. Adding
the card's identity (one input per card) changed nothing (44.0% -> 43.6%), so the missing piece is not which card it is:
an option's effect is set by the target and the later choices of the continuation, which "Play card X" does not name.
Conclusions: (1) going through predicted effects is the wrong cut at this granularity; (2) the straight description
beats rules3 on agreement by 8 points and is level on regret, with no card or spirit names in it, rollout-free; (3) the
gap to the measured-effects ceiling (48% / 3.31) is what reach would close: for a card play, which urgent lands it can
reach and what the best target would do (features.md 1.8, 5.1; the engine has `PowerCard.GetTargetSpaceOptions`).

## 2026-12-23 14:43

features.md 1.8 and 5.1, card reach: `CardReach` lists, per card in hand or in play, the lands (or spirits) the engine
says it could target now (PowerCard.GetTargetSpaceOptions; cards that must ask something first are left out) and what is
there: targets, Ravage or Build due, lands that would blight, Invader strength (sum, best, best urgent), biggest Ravage gap,
interior invaded targets, Dahan. Recorded per card under SELFPLAY_DECISIONS (`cards[].reach`, names in the header).
3 new tests (44 in the SelfPlay group). River re-collected (seeds 401-600, look:32, 185/200, 0 errors). Fit with and
without it, same games, held out: direct ranker 44.0% / regret 3.91 without, 43.9% / 3.98 with; card plays 40% -> 41%
(ceiling with measured effects 47%). Reach adds nothing here: the model does not need it to tell a card that can hit
something from one that cannot (River's cards nearly always can), and what is left (which target, and what the card then
does there) is not in a count of reachable lands. Kept in the records; no weight on it.
By prompt (rules3 / direct / measured-effects ceiling): presence placement 4% / 27-29% / 11%: the description sees what the
effects cannot, the land it goes in; Growth 16 / 29 / 37; Slow to resolve 41 / 44-47 / 56; but damage assignment 57 / 44 / 63:
rules3 is the better player there. A hybrid (the learned ranker where it beats rules3, rules3 where it does not) is the
obvious next candidate, and the real test is a game: agreement with the search is only a proxy for winning.

## 2026-12-23 12:00

Goal 2 openings run finished: 3 spirits with written strategies (32 rollouts, seeds 1-16, 17 min) and 34 others (16 rollouts, seeds 1-12, 76 min). `docs/self-play/openings.md` is the table (`scripts/openings_table.py`). Against the author's strategies: River, Lightning and Thunderspeaker agree on round 1 and mostly on round 2; the largest difference is River round 3 (search reclaims, author takes growth 2 again). The best line beats the policy's own opening by +2 to +6 invader cards.

## 2026-12-23 17:30

Reviewer reference run: 37 spirits x 10 seeds at look:16, 249 wins of 370, 0 errors (16 minutes); table in reviewer-reference.md. The 'too simple' metric ran 31-54% and did not separate simple from fiddly spirits (River 41%), so the author dropped it.

## 2026-12-23 19:00

Loss-cause survey (30 games each, look:16, board A): Vital Strength 11 wins (10 of 19 losses are time-outs at round 10), Downpour 5 (blight, round 7.7), Shifting Memory 6 (blight, round 6.9). Author paused the effort to change direction; see paused.md for the state and next steps, including the author's idea to search only growth and track choices.
