# Plan: multiplayer game engine

Goal: several spirits play one game together, each player acting on their own spirit at their own pace within a phase, with the engine keeping them in step. `SoloGame` stays as it is. The new engine, `MultiplayerGame`, is built beside it in `SpiritIsland/Multiplayer/`.

There are two phases:

1. **Engine.** Work out every detail of the engine and prove it with tests that drive it directly (no web).
2. **Web UI.** Upgrade `SpiritIsland.Web` to play it. Outlined at the end; not designed here.

The context for Phase 2 is `docs/WebClient-Plan.md` (server-side stepping, the oracle, the "Multiplayer-ready choices"). This plan builds on those and does not repeat them.

## How this file and the log work

This file is the present and the future: current design, items still to do, and open questions. It never lists finished work. `docs/multi-player/log.md` is the past: every decision and every finished step is appended there with a timestamp. When a step is finished, delete it here and add a log entry.

Powers and Invader actions that involve more than one spirit stay one action, passed to the spirit that must decide: the design and what is left are in `docs/multi-spirit/Current-Plan.md`.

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

## One spirit gives the same experience as `SoloGame` (author's requirement)

A multiplayer game with one spirit has nobody to wait for, so it adds no stops of its own: the Invader phase and Time Passes run by themselves inside `AdvanceAsync`/`ChooseAsync` (their prompts are asked of the spirit through its decision gateway, as in `SoloGame`), and the spirit only sees the menus `SoloGame` has (Init, Growth, PlayCards, Fast, Slow). `MultiplayerGame.SingleSpirit` is that mode. The gates (seat 0 starts each Invader action, the TimePasses step with its own menu, Waiting menus) are for two or more spirits. The API is not yet the same shape as `SoloGame`'s (it takes a spirit; no Start or Rewind). `SoloParity_Tests` keeps it true: every spirit plays seeded games of random picks through both engines and the menus, prompts and whole game state must match after every action (extend it with "save, load, continue" when Save and Load exist).

## How a spirit waits and is told

Waiting is state, not a held-open `await`. This follows the rule in the web plan: the server never keeps a suspended action in memory, and a pending menu is derived from saved state, never saved itself.

- A spirit that has nothing more to do in a step (it chose Done, or ran out of actions) is marked done. Done is final for the step; there is no taking it back. `AdvanceAsync(spirit)` then returns a menu of kind `Waiting` that lists the spirits still working. It never blocks.
- Who is waiting is worked out from the flags, so a game loaded from a checkpoint knows straight away.
- When the last spirit is done the engine moves to the next step. The silent reset of Time Passes asks nothing, so it runs inside the same locked commit that finished the `TimePasses` step. The Invader phase is different: it prompts, so it cannot run inside a commit (see below).
- **Notification.** At each barrier the engine raises `StepChanged(step)`, and spirits that are not yet done can be told by a smaller `SpiritDone(spirit)` event so others can show who is still working. The web layer turns these into pushes (see Phase 2).
- **A spirit asked to answer part of another spirit's action:** decided (see `docs/multi-spirit/Current-Plan.md`): it is reopened if it was done, told at once and interrupted, and if it is away the starter picks for it.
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

- An action that needs several spirits is built the same way (built, see audit finding 1): its picks, each tagged with the spirit that made it, are replayed from the start of the action each time a spirit answers, on the shared game under the lock and not on a private copy (no person is waited on while the lock is held: the run is scripted). When the run reaches a decision with no pick, the game is loaded back from a save taken just before the run, so nothing of the unfinished action stays; only the complete action is kept.
- Only a complete action is ever replayed on the shared state. `ActionScope` is `AsyncLocal` and `GameState` is not thread safe, so the commit runs on its own execution context under the lock; building an action runs on a private copy of the game.
- The long-lived "one task per spirit waiting on a human" style of `SoloGame.StartAsync` is not used. Multiplayer is **stepwise only**: `AdvanceAsync`/`ChooseAsync` per spirit, with the picks supplied together.
- Marking a spirit done with a step ("Done", or no actions left) is an action too, and is committed the same way. If it is the last spirit to finish, the barrier is crossed inside that same locked commit and, when that barrier is the end of the `TimePasses` step, the silent reset, which asks nothing, runs there.
- Every committed action bumps one **game-wide checkpoint version**. A rejected action does not.
- `GameOverException` from a commit ends the game for everyone: every spirit's next menu is `GameOver`.

## Audit findings: what assumes one spirit

Findings from reading the code, and what to do about each.

1. **Powers that involve more than one spirit stay one action (decided 2026-11-26; this replaces the earlier decision to split them into single-spirit actions).** A power, card or mod that needs another spirit's answer just asks that spirit. Nothing is split and nothing is queued. The first spirit starts the action; when a decision comes up for a different spirit, the action so far is saved as its list of picks and presented to that spirit; this goes on until the action is complete, then it is committed under the lock or rejected and started over. It is optimistic, as in the section above. The cards keep their original layout; only bug fixes were made to them. The reasons and the open design questions are in `docs/multi-spirit/Current-Plan.md`. The powers involved are listed in `docs/multi-spirit/SecondarySpirits.md`, the space mods that ask a spirit a question in `docs/multi-spirit/SpaceModDecisions.md`.

   What the engine provides (built for Fast and Slow actions, see the log): each recorded pick says which spirit made it; a run of the action stops at the first decision of another spirit that has no pick, undoes the action and asks that spirit (`MultiplayerGame.QuestionsFor`/`AnswerAsync`, a side channel next to the spirit's own menu); the pending picks are data (saved and loaded with the game), never a suspended `await`; a replay that fails, or draws different cards, drops the action so its owner starts it over; a spirit that was done is reopened to answer; after `PendingTimeout` (2 minutes) the owner may answer for a spirit that has not.
   - **Fear and blight cards** (`ForEachSpirit`, 44 files) resolve immediately, before anything else proceeds. Every spirit is asked in seat order, one at a time, as `EachSpirit` does (decided by the author). A Fear card is one Invader action: seat 0 is asked live and every other spirit on its side channel (tested with Retreat and Wary of the Interior in `MultiplayerGame_Tests`); a blight card drawn inside an action is asked the same way. Later each spirit submits its choices as one sequence that locks the game while they are played; if a choice is no longer available the lock rejects it and the spirit picks again.
   - **Questions in the Invader phase (decided 2026-11-28, built for seat 0's actions):** an action of the Invader phase is run like a Fast or Slow action: seat 0 is asked as always, and a decision of any other spirit stops the action, which keeps its picks and asks that spirit on its side channel (`QuestionsFor`/`AnswerAsync`); it is run again with the picks when answered. The Invader action is blocked until then. Later, all boards run in parallel and each spirit answers its own board's questions on its front channel (see `docs/multi-spirit/Current-Plan.md`).
   - **Ideas, not decided:** pass-the-hat actions, ravages and the `ForEachSpirit` cards could run in parallel to speed up play; some actions that default to seat 0 could default to the spirit whose board the action happens on. The places involved are listed in `docs/multi-spirit/SeriesAndSeatZero.md`.
2. **The Invader phase is gated, one action at a time (decided 2026-11-27, built; called a "unit" until 2026-11-28, renamed `InvaderAction` because "unit" also means a token).** The phase is cut into actions that are resolved strictly one after another: the pre-invader actions, each activated Fear card, then for each slot (Ravage, Build, Explore) each card's lands one land at a time (a land's Ravages, Builds or Explores together), then the end of a card or slot where it has something to do, then advancing the deck and the post-invader actions. Each action is resolved before the next starts, so every spirit is held at the gate. Seat 0 starts each action: during the Invaders step its menu is `MenuKind.Invaders` (`MultiplayerGame.NextInvaderAction` says what is next) and every other spirit gets a Waiting menu. Who is asked inside an action is up to the engine code: a Fear card asks each spirit its own part (`EachSpirit`, in seat order), and a land's actions ask the spirit of that land's board (`Board.FindSpirit()`). The two prompts that used to go to seat 0 now go to the board's spirit (the Blight cascade) and the spirit that played the card (Dream of the Untouched Land's skip-board mod). One at a time, not at once, is deliberate for now. A card whose engine replaces `ActivateCard` (Scotland, Habsburg, Russia level 6) is one action for the whole card. A spirit's "done" flag is not used for the Invader phase; the phase ends when every action has run (`Lockstep.FinishInvaders`). Marking seat 0 done with Fast is its own commit, and the Invader actions are never bundled into it.

   Seat 0 is asked live, through its decision gateway, while its action runs (the driver answers them); a decision of any other spirit stops the action and is put to that spirit on its side channel (see the questions bullet in audit finding 1). Ideas, not decided: spirits answering at the same time within a gate, with every board running in parallel (the author's eventual plan: it needs per-spirit Fear parts and per-board Ravage, Build and Explore, and care with the cross-board effects); and the other places that ask seat 0 or the board's spirit, listed in `docs/multi-spirit/SeriesAndSeatZero.md`.
3. **Time Passes prompts in one place (decided 2026-11-27, built).** Time Passes is called once at the Slow barrier and asks nothing of anyone, except `Reclaim1InsteadOfDiscard` (added by Gift of Constancy and `Cmd.Reclaim1CardInsteadOfDiscarding`), which asks the spirit to reclaim one played card (`TimePassesOrder.Early`). Everything else registered (`Tokens_ForIsland`, `Healer`, each `Spirit`, strife and weave cleanups and so on) is silent. The prompting actions implement `IPromptsSpiritWhenTimePasses` (it names the spirit asked). In a multiplayer game they are answered in the `TimePasses` step, each by its own spirit as an ordinary action (menu `MenuKind.TimePasses`), and `GameState.RunTimePassesPromptAsync` removes each once run, so the reset never runs one a second time. The last spirit to finish the step runs the silent reset in its own commit, just before the game moves to the next round. The card code and the solo game do not change: solo still runs the early action inside Time Passes. A prompting action added after its spirit has finished the step (not expected: they are added by powers during the round) is refused with an exception instead of being run by the reset.
4. **`Spirits.Single()`.** Used by `SoloGame`, the MCP server and the web view builders. Those stay solo-only and are not changed. New code takes a spirit.
5. **Statics.** The only per-game ambient state found in the core is `UserGateway.UsePreselect` (an `AsyncLocal`), which is a per-driver preference and is fine. Everything else is per `GameState`. Re-check once two spirits are in one game, since solo cannot show the failure.
6. **`Spirit.PromptTimeout` and `Suspended` (built).** `MultiplayerGame.PromptTimeout` sets it on every spirit. A prompt that is not answered in time undoes the commit it belongs to (the game is loaded from just before it; with one spirit the Invader phase keeps the answers to its earlier actions) and the call returns `MenuKind.Suspended` carrying that save; the other spirits are untouched. The spirit asks again to start the action over.
7. **Phase is global and stays so.** `GameState.Phase` has about 16 uses, all of which assume one phase; strict lockstep keeps that true. `Init` is a step too: see the table.

## Save format and setup

- Built: `MultiplayerGame.Save`/`Load` and `MultiplayerGameFile` beside `SoloGameFile` (below is what it holds; a game that is over is not saved as over). Any state added later has to round-trip. The original note:
- A new `MultiplayerGameFile` beside `SoloGameFile`. It holds the `GameConfiguration`, the global checkpoint version, the current step, each spirit's done flag, the `InvaderCursor`, and the `GameState` snapshot as `SoloGame.Save` does today.
- `GameConfiguration.Spirits` is already an array and `GameState` already takes several spirits and boards. Check that new-game setup (boards, adversary, scenario, seat order) works for 2 to 4 spirits, and write down what a "seat" is: its index in `Spirits`, which is also its board.
- Keep the engine's save/restore rules (see the doc comment on `GameState.RestoreFromJson`). Every new piece of state has to round-trip.

## Steps

Each step ends with tests passing and is committed on its own.

1. **Fear cards, blight cards and the other seat-0 prompts.**
   - **Already true:** a spirit other than the one running an action is asked through its side channel, so Fear cards and blight cards already ask each spirit its own part.
   - **To do: play every Fear card (30) and every blight card (13) in the Invader phase both ways** and compare the end states, as `InvaderMods_Tests` does for the mods.
   - **To do: check the other prompts** in `docs/multi-spirit/SeriesAndSeatZero.md` that ask seat 0 or the board's spirit.
   - **Later:** every board in parallel, and each spirit submitting its choices as one sequence under a lock, as decided for Fear and blight.
2. **Stepwise-replay support**: a way to ask "apply this spirit's picks against the newest checkpoint, accept or reject", the call Phase 2 needs. The run-again-with-picks of an action that spans spirits is built (`PendingAction`, `AnswerAsync`) but it only starts from a pending action; this call is for one spirit's whole action built elsewhere (the web client). Test an action that becomes invalid because another spirit moved a token first (a dropped pending action is already tested for a pick that is no longer offered).
3. **Random-play coverage** like `EverySpirit_Tests`, with 2 and 3 spirits over many seeds, to flush out hidden single-spirit assumptions. Include one game played to the end.

Tests to write along the way (the engine's, not the web's): no spirit is ever offered Fast while another is still in Growth, and likewise for every row of the table; the Invader phase runs exactly once per round with any number of spirits; a spirit with a pending "reclaim 1 played card" is asked in the `TimePasses` step, before the reset, and the others are done at once; a win or loss releases everyone; load-then-advance gives the same waiting state as before saving; solo games are unaffected (the existing solo tests stay green and `SoloGame` is not edited except for anything the audit forces).

## Phase 2: web UI (outline)

Not designed yet; written down so Phase 1 does not make it harder.

- The oracle's request shape stays `{ checkpointVersion, picks[] }`, plus the spirit being played. A stale version means replay (engine step 2), not 409. An action that passes between spirits carries its pending picks and which spirit made each (built: `PendingAction`).
- The engine events become server push (SSE or WebSockets), and the client re-renders from any pushed view (rule 4 of the web plan's multiplayer-ready choices). The events are `StepChanged`, `SpiritDone`, `ActionCommitted`, `QuestionsChanged` (look at `QuestionsFor` again: another spirit's action waits for this spirit, or no longer does) and `ActionDropped` (an action started over, and why).
- After a rejection, show what the other spirits did (their log lines) and highlight what changed on the board.
- A "waiting for ..." banner naming the spirits still working in the step.
- A game record, new-game flow and seat claiming for several players. Lobby, accounts and dropped or idle players are separate, later work.
- `GameView.spirits` with `viewerSpiritId` already exists; make the other spirits' panels read-only and show their badges as drop sites for powers that target a spirit.

## Known bugs (deferred)

None at the moment. The ones found while building this (Keep Watch, Finder's Lay Paths, Sun's extra energy, Plague Ships, Fear Pushes Invaders, Draw Towards a Consuming Void, and the save and load problems) are fixed on `main`; see the log.

## Open questions

None at the moment.
