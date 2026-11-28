# Plan: multiplayer game engine

Goal: several spirits play one game together, each player acting on their own spirit at their own pace within a phase, with the engine keeping them in step. `SoloGame` stays as it is. The new engine, `MultiplayerGame`, is built beside it in `SpiritIsland/Multiplayer/`.

There are two phases:

1. **Engine.** Work out every detail of the engine and prove it with tests that drive it directly (no web).
2. **Web UI.** Upgrade `SpiritIsland.Web` to play it. Outlined at the end; not designed here.

The context for Phase 2 is `docs/WebClient-Plan.md` (server-side stepping, the oracle, the "Multiplayer-ready choices"). This plan builds on those and does not repeat them.

## How this file and the log work

This file is the present and the future: current design, items still to do, and open questions. It never lists finished work. `docs/multi-player/log.md` is the past: every decision and every finished step is appended there with a timestamp. When a step is finished, delete it here and add a log entry.

Review markers: text marked **NEEDS REVIEW** was written for an earlier design, or for the current direction, and has not been checked against the rest of this plan. The current direction for powers that involve more than one spirit is in `docs/multi-spirit/Current-Plan.md`: they stay one action, passed to the spirit that must decide.

Where to start reading the code: `SpiritIsland/Solo/SoloGame.cs` (the stepwise engine this one mirrors), `SpiritIsland/Invaders/InvaderPhase.cs`, `SpiritIsland/Core/GameState.cs`, `SpiritIsland/SpiritParts/Spirit.cs`, `SpiritIsland/Users/UserGateway.cs` (how decisions reach a spirit), `docs/multi-spirit/SecondarySpirits.md` (every power where a second spirit decides). Tests are in `SpiritIsland.Tests`.

## Sync: strict lockstep

There is one sync rule and no options: **no spirit starts a phase until every spirit has finished the previous one.**

| Spirit may not start... | until every spirit has finished... |
|---|---|
| Growth of round 1 | Init (ocean and beast placement, as `RoundStep.Init`) |
| Fast | Growth (including Play cards) |
| the Invader phase | Fast |
| Slow | the Invader phase |
| Time Passes | Slow |
| Growth of the next round | Time Passes (the silent reset runs at this barrier) |

The Invader phase belongs to the whole game, so it runs once, not once per spirit. Time Passes has two parts. First a step in which each spirit answers its own time-passes prompts: today only `Reclaim1InsteadOfDiscard` (Gift of Constancy, Favors of Story and Season), which asks the spirit to reclaim one played card while the cards are still in play. A spirit with nothing to answer is done at once, so most games pass through it without a pause. When the last spirit has finished it, the silent reset (everything else registered for Time Passes) runs once, so everyone goes through it at the same moment. An optional looser mode (spirits running ahead into the next round) was considered and dropped; it can be added later as a different list of rules, but nothing is built for it now.

Because everyone is always in the same phase, the state is small:

- **One game-wide step**, the `RoundStep` that `SoloGame` already has (`Growth`, `PlayCards`, `Fast`, `Invaders`, `Slow`, and a `TimePasses` step that only the multiplayer engine has (it is in `SyncStep`); the silent reset is the move from `TimePasses` back to `Growth`), plus the `InvaderCursor`.
- **One flag per spirit**: done with the current step or not.
- When the last spirit is marked done, the engine moves the whole game to the next step and clears the flags. That moment is the barrier. This is the class `Lockstep` in `SpiritIsland/Multiplayer/Lockstep.cs`: it knows nothing about `GameState`, takes seats (indexes into `Spirits`), and its `MarkDone` returns a `StepAdvance` whose `NewRound` flag tells the engine to run the silent reset once. `GameState.Phase` stays a single global value, so it does not need to be made per spirit.

## How a spirit waits and is told

Waiting is state, not a held-open `await`. This follows the rule in the web plan: the server never keeps a suspended action in memory, and a pending menu is derived from saved state, never saved itself.

- A spirit that has nothing more to do in a step (it chose Done, or ran out of actions) is marked done. Done is final for the step; there is no taking it back. `AdvanceAsync(spirit)` then returns a menu of kind `Waiting` that lists the spirits still working. It never blocks.
- Who is waiting is worked out from the flags, so a game loaded from a checkpoint knows straight away.
- When the last spirit is done the engine moves to the next step. The silent reset of Time Passes asks nothing, so it runs inside the same locked commit that finished the `TimePasses` step. The Invader phase is different: it prompts, so it cannot run inside a commit (see below).
- **Notification.** At each barrier the engine raises `StepChanged(step)`, and spirits that are not yet done can be told by a smaller `SpiritDone(spirit)` event so others can show who is still working. The web layer turns these into pushes (see Phase 2).
- **NEEDS REVIEW: a spirit asked to answer part of another spirit's action.** Under the current direction (item 1 of the audit findings) a spirit can be waited on by an action it did not start. Open: does that spirit count as "not done", can it be reopened if it was already done, is it told, and what happens if it is away.
- **`WaitForStepAsync(spirit, ct)`** is a convenience for in-process drivers (tests, a console player): a `TaskCompletionSource` completed by the same event. It is a view of the state and is never saved.

## Optimistic actions: build without locks, commit under a lock

A spirit builds an action as if no other spirit existed. Nothing is locked while the player is choosing, however long that takes. When the action is complete, the engine locks the game and tries to play all of its decisions at once on the current game state.

1. **Build.** The player works against a game state as of some checkpoint version V (the picks are kept by the client and the server steps them, as in the web plan; the engine keeps nothing waiting).
2. **Commit.** The engine takes the game lock, loads the newest state (version V' >= V), and replays the picks in order, matching each by option text.
3. **All valid:** the action is committed, the global version goes up, the lock is released, and the other spirits' next requests see the new state.
4. **Any pick not valid** (the option is no longer offered): nothing is applied, the game is as it was, the player is told which pick failed and gets the current state, and builds the action again.

The lock is held only for the replay-and-commit, which has no human in it, so it is short.

Decided:
- **"Valid" means the option is still offered.** A pick that is still offered but now does something different from what the player saw is accepted. Detecting that is not attempted.
- **A rejection reports everything**: the pick that failed, the log of what other spirits committed since the player's version, and the current game state. The engine returns the log entries and the failed pick; Phase 2 decides how to highlight what changed on the board (a state difference between the player's version and the current one is the likely source).
- **A rejected action starts over.** None of its picks are kept.
- **No building while waiting at a barrier.** A spirit that is done with a step has nothing to build until the last spirit finishes, because the game has one phase shared by everyone.

- **NEEDS REVIEW:** an action that needs several spirits is built the same way: its picks, each tagged with the spirit that made it, are stepped on a private copy and only the complete action is replayed on the shared state.
- Only a complete action is ever replayed on the shared state. `ActionScope` is `AsyncLocal` and `GameState` is not thread safe, so the commit runs on its own execution context under the lock; building an action runs on a private copy of the game.
- The long-lived "one task per spirit waiting on a human" style of `SoloGame.StartAsync` is not used. Multiplayer is **stepwise only**: `AdvanceAsync`/`ChooseAsync` per spirit, with the picks supplied together.
- Marking a spirit done with a step ("Done", or no actions left) is an action too, and is committed the same way. If it is the last spirit to finish, the barrier is crossed inside that same locked commit and, when that barrier is the end of the `TimePasses` step, the silent reset, which asks nothing, runs there.
- Every committed action bumps one **game-wide checkpoint version**. A rejected action does not.
- `GameOverException` from a commit ends the game for everyone: every spirit's next menu is `GameOver`.

## Audit findings: what assumes one spirit

Findings from reading the code, and what to do about each.

1. **Powers that involve more than one spirit stay one action (decided 2026-11-26; this replaces the earlier decision to split them into single-spirit units).** A power, card or mod that needs another spirit's answer just asks that spirit. Nothing is split and nothing is queued. The first spirit starts the action; when a decision comes up for a different spirit, the action so far is saved as its list of picks and presented to that spirit; this goes on until the action is complete, then it is committed under the lock or rejected and started over. It is optimistic, as in the section above. The cards keep their original layout; only bug fixes were made to them. The reasons and the open design questions are in `docs/multi-spirit/Current-Plan.md`. The powers involved are listed in `docs/multi-spirit/SecondarySpirits.md`, the space mods that ask a spirit a question in `docs/multi-spirit/SpaceModDecisions.md`.

   What the engine has to provide (**NEEDS REVIEW**: written for the current direction, not yet checked against the lockstep design):
   - Each recorded pick says which spirit made it. Replay stops at the first decision with no pick; if that decision belongs to another spirit, the result is a `Waiting`-style answer naming that spirit, with its options.
   - The pending pick list is data, never a suspended `await`, so it fits "waiting is state". Where it lives, how the spirit that must answer is told, and what happens if that spirit is away are open.
   - Replay must be deterministic from the game state and the picks. Drawing from a deck is the likely exception.
   - When replay fails, what is kept: the valid picks up to the first bad one, or nothing (the section above currently says nothing).
   - **Fear and blight cards** (`ForEachSpirit`, 44 files) resolve immediately, before anything else proceeds. For now every spirit is asked in seat order, one at a time, as `EachSpirit` does today (decided by the author). Later each spirit submits its choices as one sequence that locks the game while they are played; if a choice is no longer available the lock rejects it and the spirit picks again. How this fits the Invader step is **NEEDS REVIEW**.
   - **Ideas, not decided:** pass-the-hat actions, ravages and the `ForEachSpirit` cards could run in parallel to speed up play; some actions that default to seat 0 could default to the spirit whose board the action happens on. The places involved are listed in `docs/multi-spirit/SeriesAndSeatZero.md`.
2. **The Invader phase is played by seat 0, one step at a time.** Decided: seat 0 (the spirit at index 0 of `Spirits`) decides, always. Because those prompts need a person, the phase cannot run inside a commit. Each `InvaderPhase.StepAsync` step (pre-invader, each fear card, each slot, advance, post-invader) is an action seat 0 builds and commits like any other, with the `InvaderCursor` moving at each commit; the other spirits wait. Parts that belong to each spirit (a fear card's "each player" effects) are asked of those spirits themselves, not answered by seat 0 (item 1), and the next step waits for them. A step that prompts nobody can be run automatically. Marking seat 0 done with Fast (like any spirit) is its own commit, and the Invader steps are never bundled into it: if seat 0 is the last to finish Fast, that commit completes and crossing the barrier ends it; seat 0 then builds the first Invader step as a separate unit of work. If another spirit finishes Fast last, seat 0 is released to start the Invader steps. The phase ends when `StepAsync` returns false, which is the Invader barrier. A spirit's "done" flag is not used for the Invader phase.

   **NEEDS REVIEW:** this item was written when the "each player" parts were going to be queued units, and when seat 0 was to decide every prompt of the Invader phase. The units are gone (item 1). The author has since suggested that some actions that default to seat 0 could default to the spirit whose board it is (`Board.FindSpirit()` already does this for board actions), and that ravages could run in parallel. Neither is reconciled with "seat 0 decides, always" yet; the seat-0 places are listed in `docs/multi-spirit/SeriesAndSeatZero.md`.
3. **Time Passes prompts in one place (decided 2026-11-27).** Time Passes is called once at the Slow barrier and asks nothing of anyone, except `Reclaim1InsteadOfDiscard` (added by Gift of Constancy and `Cmd.Reclaim1CardInsteadOfDiscarding`), which asks the spirit to reclaim one played card (`TimePassesOrder.Early`). Everything else registered (`Tokens_ForIsland`, `Healer`, each `Spirit`, strife and weave cleanups and so on) is silent. Decided: the prompting actions are answered in a `TimePasses` step, each by its own spirit as an ordinary action, before the silent reset (see the sync section). The card code and the solo game do not change: solo still runs the early action inside Time Passes. **NEEDS REVIEW:** how the engine tells which registered time-passes actions prompt a spirit (a flag or an owner on `IRunWhenTimePasses`), and that each one is run once, either in the step or in the reset, never in both.
4. **`Spirits.Single()`.** Used by `SoloGame`, the MCP server and the web view builders. Those stay solo-only and are not changed. New code takes a spirit.
5. **Statics.** The only per-game ambient state found in the core is `UserGateway.UsePreselect` (an `AsyncLocal`), which is a per-driver preference and is fine. Everything else is per `GameState`. Re-check once two spirits are in one game, since solo cannot show the failure.
6. **`Spirit.PromptTimeout` and `Suspended`.** Today a timeout rolls back to the checkpoint and returns `Suspended`. In multiplayer a timeout rolls back one spirit's unfinished action only (nothing has been applied yet, since actions commit only when complete); define what `Suspended` means per spirit.
7. **Phase is global and stays so.** `GameState.Phase` has about 16 uses, all of which assume one phase; strict lockstep keeps that true. `Init` is a step too: see the table.

## Save format and setup

- A new `MultiplayerGameFile` beside `SoloGameFile`. It holds the `GameConfiguration`, the global checkpoint version, the current step, each spirit's done flag, the `InvaderCursor`, and the `GameState` snapshot as `SoloGame.Save` does today.
- **NEEDS REVIEW:** if a pending multi-spirit action (a pick list with the spirit of each pick) is kept on the server, it has to be saved and restored too.
- `GameConfiguration.Spirits` is already an array and `GameState` already takes several spirits and boards. Check that new-game setup (boards, adversary, scenario, seat order) works for 2 to 4 spirits, and write down what a "seat" is: its index in `Spirits`, which is also its board.
- Keep the engine's save/restore rules (see the doc comment on `GameState.RestoreFromJson`). Every new piece of state has to round-trip.

## Steps

Each step ends with tests passing and is committed on its own.

1. **`MultiplayerGame` skeleton**: construct from a `GameState` with several spirits, `AdvanceAsync(spirit)`/`ChooseAsync(spirit, ...)` over the same steps as `SoloGame`, `Waiting` menus, the action lock, the global version and the events.
2. **Shared steps**: the Invader phase played by seat 0 step by step (NEEDS REVIEW, see audit item 2); the `TimePasses` step, in which each spirit answers its own prompting time-passes actions, then the silent reset run once.
3. **Actions that span spirits (NEEDS REVIEW):** the pick list tagged by spirit, replay that stops at the first decision with no pick and answers "waiting for spirit X", appending that spirit's picks, then commit or restart. First with one small power where the target decides, for example Boon of Resilient Power. The open design questions are in `docs/multi-spirit/Current-Plan.md`.
4. **Fear and blight cards and the Invader step (NEEDS REVIEW):** they resolve immediately, before anything else, with every spirit asked in seat order one at a time; the Invader step waits for them.
5. **Other audit fixes**: the per-spirit `PromptTimeout` and `Suspended` meaning (audit item 6 above).
6. **Save and load** at any point, including while some spirits are done and others are not, a game saved in the middle of the Invader phase, and (NEEDS REVIEW) a pending multi-spirit action.
7. **Stepwise-replay support**: a way to ask "apply this spirit's picks against the newest checkpoint, accept or reject", the call Phase 2 needs. Test an action that becomes invalid because another spirit moved a token first.
8. **Random-play coverage** like `EverySpirit_Tests`, with 2 and 3 spirits over many seeds, to flush out hidden single-spirit assumptions. Include one game played to the end.

Tests to write along the way (the engine's, not the web's): no spirit is ever offered Fast while another is still in Growth, and likewise for every row of the table; the Invader phase runs exactly once per round with any number of spirits; a spirit with a pending "reclaim 1 played card" is asked in the `TimePasses` step, before the reset, and the others are done at once; a win or loss releases everyone; load-then-advance gives the same waiting state as before saving; solo games are unaffected (the existing solo tests stay green and `SoloGame` is not edited except for anything the audit forces).

## Phase 2: web UI (outline)

Not designed yet; written down so Phase 1 does not make it harder.

- The oracle's request shape stays `{ checkpointVersion, picks[] }`, plus the spirit being played. A stale version means replay (engine step 7), not 409. **NEEDS REVIEW:** an action that passes between spirits also has to carry its pending picks and which spirit made each.
- The engine events become server push (SSE or WebSockets), and the client re-renders from any pushed view (rule 4 of the web plan's multiplayer-ready choices).
- After a rejection, show what the other spirits did (their log lines) and highlight what changed on the board.
- A "waiting for ..." banner naming the spirits still working in the step.
- A game record, new-game flow and seat claiming for several players. Lobby, accounts and dropped or idle players are separate, later work.
- `GameView.spirits` with `viewerSpiritId` already exists; make the other spirits' panels read-only and show their badges as drop sites for powers that target a spirit.

## Open questions

None at the moment.
