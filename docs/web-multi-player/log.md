# Web multiplayer log

What has been done and decided, oldest first. The plan is `docs/web-multi-player/plan.md`, which holds only what is left.

## 2026-11-28 18:28 (step 1)

Game host: `MultiGameHost` loads a saved game for each call under the game's own lock, runs it in its own execution context, and saves it (`SpiritIsland.Web/Multi/`). Decision: nothing is held in memory between calls (the 2-minute rule compares the saved `AskedAt` with the clock, so no timer is lost by unloading). Tested: restart, unknown ids, one call at a time per game, four games at once equal to the same games alone.

## 2026-11-28 19:08 (steps 2 and 3)

Lobby: `LobbyService` and `/api/lobbies` (create, get, join, leave, spirit, settings, start), seats identified by a secret token in `X-Seat-Token`; starting builds the game with the lobby's id and tokens. Client: "Play with others", `TableScreen` at `#/table/<id>`, seats kept in `localStorage` (`tables.ts`). Not yet tried in a browser.

## 2026-11-28 19:49 (steps 4 and 5, server)

Table endpoints: `GET /api/tables/{id}` (view), `GET .../static`, `POST .../step`, `.../submit`, `.../answer`, every call with the seat token (`TableService`, `TableEndpoints`, `TableViews`). Each seat's view hides the other spirits' hands and discards. Found while building: (1) the Time Passes prompt could not be answered with picks, so `MultiplayerGame.TimePassesAction` and `ActionKind.TimePasses` were added (test in `MultiplayerGame_Tests`); (2) two actions of a menu can have the same title (River's growth), so `MultiplayerGame.MenuTitles` numbers the repeats "[2]"; (3) after a step is undone the engine loads the game again, so card objects are new instances: compare titles, not references. `NextDecision` now carries the engine's `IDecision` so the web can show each option's target. A new game starts in the Init step; a spirit with no starting action waits for the others.

## 2026-11-28 19:51 (step 6, server)

Push: `ChangeHub` keeps, per lobby or game id, a one-slot channel for each watcher (a slow watcher sees only the newest revision). `MultiGameHost` and `LobbyService` publish after saving a changed game. Decision: the event carries no data, so each seat's view is still built in one place (`TableService`). SSE endpoints for lobbies (no token) and tables (seat token). The browser's `EventSource` cannot send headers, so the client will read the stream with `fetch`.

## 2026-11-28 19:53 (steps 6 to 8, client)

Client: `api/events.ts` (fetch-based event stream with back-off), `table.ts` (`useTable`: the same state/actions shape as the solo `useGame`, so `GameScreen` is reused), `TableBar.tsx` (step, done flags, waiting note, questions tray), `TablePlay.tsx`. Decisions: the step menu is shown as a decision whose options are the action names; the action and its picks are the trail the decision panel already shows; Undo steps back one pick and then to the menu; a Done pick is submitted at once. Known gap: no browser was available here, so none of the table screens has been tried; the logic is type-checked only.

## 2026-11-28 19:56 (steps 9 and 10)

Several boards: tests of the server's geometry for 2 to 4 boards all passed without changes; the client now labels the boards and fills the screen with the player's own. Log: the engine keeps the entries of each commit (`CommittedAction.Entries`, besides their text), the host appends them to the record after each call, filtered the way the solo log is; `TableView.Log` is the same for every seat. Decision: the log is not per seat (everything on the table is public); hidden information stays out of it because the log shows only what the solo log shows.

## 2026-11-28 21:04 (log format, step 12 started)

Headings now carry the time (the earlier ones use the time of the commit they describe). Step 12 started: `TableRandomPlay_Tests` plays 2 and 3 seats through the real endpoints with random choices; a full run is slow (about 0.15 s per action over HTTP), so it is kept to 5 seeds of 90 actions per seat count.

## 2026-11-29 08:38 (step 12: random play over the endpoints found three things)

`TableRandomPlay_Tests` (2 and 3 seats, random spirits, random actions and answers, all through HTTP) found:
1. **A finished game was not saved as finished.** The engine does not save "game over" (see its save docs), so after the host's next load the game looked alive again, with the action that ended it left behind as a pending one that nobody could answer: every seat showed Waiting for ever. The record now keeps how the game ended (`OverOutcome`, `OverCause`); the view then shows the result and every action call is refused with "The game is over."
2. **Looking at an action that would end the game left it behind as a waiting action** (`RunPendingCoreAsync` removed it only on some paths). Fixed for the game-over and the generic failure paths.
3. **A decision asked outside an action built from picks waits for ever.** The host now sets `MultiplayerGame.RefuseLivePrompts`: such a decision throws `LivePromptException` naming the spirit and the prompt instead of hanging the call (a hung call also kept the thread pool from running the client's timeout, so the whole test run hung). Whether any real decision does this is what the random games will show.
Also: runs of random games over HTTP are slow (about 0.15 s per action), so the test is 5 seeds of 90 actions for each of 2 and 3 seats.

## 2026-11-29 10:38 (the plan now lists only what is left; decisions in force)

The plan had been keeping "Built:" notes; they are here in the log instead. The six decisions agreed at the start, kept for reference:
1. A game is loaded for each call under its own lock, run in its own execution context, saved, and dropped; any number of games run at once; a small cache only if measuring asks for it.
2. Server-sent events, one stream per lobby or table (and seat), plain POSTs for everything a player does.
3. A push carries only a revision number; the client fetches its own view.
4. A secret seat token per player, no accounts; the shared access token stays as the outer door.
5. A seat sees what is on the table (presence, cards in play, energy, elements), not other spirits' hands or discard piles.
6. 2 to 4 seats, one board per seat (A, B, C, D by seat).

Also done since the last entry: `EndGrowth` is an action a client builds when ending Growth asks the spirit something (Hearth Vigil gathers a Dahan; `MenuKind.EndGrowth`, `MultiplayerGame.EndGrowthAction`; it is tried first and is simply done when it asks nothing); the lobby's options list each spirit's aspects and the table screen has an aspect choice. Random play over the endpoints: 15 of 16 games pass; the failing one is in the plan.

## 2026-11-29 11:28 (the "fix first" items, and the client in a real Chrome)

All four items of the plan's "Fix first" list are done and removed from it:
1. **The failing random game (3 seats, seed 5).** Not a changing option text: Wounded Waters Bleeding's restore only *added* what its claimed healing cards change and never undid it, so looking at an action that claims "Serene Waters" (a preview, then a rollback) left the card claimed and the host saved it; later options differed. Fixed on `main` (`a6e4c6f1`) with a solo test (`Restoring_WoundedWatersBleeding_TakesAwayAHealingCardClaimedSince`) and this branch was rebased onto it. The "not offered" message of a pick now lists what was offered.
2. **Live prompts.** `EverySpirit_CanPlayAtATable` plays each of the 37 spirits at a table (with a partner, 60 actions) and 50 random games of 25 seeds each for 2 and 3 seats (`TABLE_SEEDS=25`) pass: no decision was asked outside an action built from picks beyond the Growth end already fixed. The default run is 5 seeds a seat count.
3. **Options with the same text.** A pick names an option by `PickIds`: its text, and "text [2]", "text [3]" for repeats, in the engine's matching, in the decision the web sends and in the questions of the side channel (`PickIds_Tests`).
4. **The client in a browser.** Tried in a real Chrome (driven with puppeteer-core, no browser tools were available): two players in separate browser contexts make a table, join by link, see each other appear without a click (the event stream), choose spirits, start, and take turns through Growth, playing cards, Fast powers with targets and the Invader phase, with no page errors and no failed requests. `npm run smoke` (`SpiritIsland.Web/client/scripts/table-smoke.mjs`) repeats this against a running server and fails on any page error; it passed 3 times in a row. Small things the browser showed and were fixed: the Invader-phase banner said "You are done: waiting for Ann" (it now says who is running the Invader phase) and the Command the Beasts checkbox sat above its label.

## 2026-11-29 11:43 (decision: absent players)

Decided with the author: no skipping. A table's only choices for an absent seat are Wait and Hand the seat over. A player who leaves can hand their seat over at once. When the seat has been absent for a set time (5 minutes by default, configurable at startup) any seat may hand it over. The spirit and its game state stay with the seat; the old token stops working; a new link claims it. The plan (step 8) was rewritten to this and the open question "can a player leave and another take the seat" is answered yes.

## 2026-11-29 12:09 (steps 1 to 6 closed)

Every leftover of the old steps 1 to 6 was done or moved to a named future feature; the plan's steps were renumbered (the old 7 to 10 are now 1 to 4).
Done:
- **Host (old 1):** the host takes the clock and the 2-minute limit (`MultiGameHost.Clock`, `PendingTimeout`; the limit is the setting `Tables:PendingTimeoutMinutes`). Tests: a question waiting for another spirit survives a load, the owner sees what its action waits for and when it may answer for the other spirit, and after the time it may. A late-game call (load, run, save) takes about 17 ms (median of the second half of 200 calls; the save file is 9 KB), so there is no cache.
- **Lobby (old 2):** the creator chooses the board of each seat, or random boards drawn when the game starts (`LobbySettings.Boards`, `RandomBoards`; a choice must fit the seats, be real boards and not repeat one). Tests in `Lobby_Tests`; settings controls on the table screen.
- **Joining (old 3):** a seat link (`#/table/<id>/seat/<token>`; the token is after the #, which a browser never sends) gives the seat to the browser that opens it and is then removed from the address bar (`tables.ts`, `TableScreen`, menu item "Copy my seat link"). Covered by `npm run smoke`. A replacement for a seat is part of the absent-players step.
- **Playing a table (old 4):** a log line says whose it is (`TableLogLine.Step`, `CommittedAction.Step`: the Invader phase's lines are nobody's).
- **Side channels (old 5):** the tab title carries the number of questions and a short beep sounds for a new one (menu item turns it off, remembered); the seat whose action waits sees who it waits for and a countdown to when it may answer for that spirit (`WaitingView`, `MultiplayerGame.WaitingActionOf`); everybody sees the next Invader action (`TableView.InvaderNext`, `MultiplayerGame.UpcomingInvaderAction`). The questions of the Invader phase's own prompts go through the same tray (tested by the random games). The Suspended menu cannot happen on the web: the host sets no prompt timeout and refuses live prompts, so nothing waits for a person; nothing to build.
- **Several boards (old 6):** the menu lists "Show the whole island" and each board (the player's own is the default); presence colours at a table are spread round the colour wheel by seat so two spirits never look alike (`spreadPresenceHues`); boards G and H and mixed pairs are tested for geometry (`MultiBoardView_Tests`); crowded lands were looked at in Chrome and read well.
Moved to the plan's "Also worth thinking about": spectators; drag and drop and one-pick powers at a table (with every spirit's badge as a drop site); showing on the board what other spirits changed; free pan and zoom and rotating the island.

## 2026-11-29 12:27 (a bug the every-spirit games found in the new Invader preview)

Looking ahead at the next Invader action (`UpcomingInvaderAction`, added for the banner) threw `GameOverException` in a game that had just been lost (a Ravage destroyed a spirit), so the submit that ended the game came back as an error. It now returns null when the game is over, and catches the exception. Found by `EverySpirit_CanPlayAtATable` (Wandering Voice, Rising Heat); the full Web suite (208) and the multiplayer engine tests (581) pass.

## 2026-11-29 12:56 (game-over screen; absent players and handing a seat over)

**Game-over screen.** When a game ends every seat gets a panel with Victory or Defeat, the cause, the round and who played which spirit, with "Look at the island" and "Back to the start" (`TableBar`). The server already kept how the game ended in the record and refused further actions; a new test plays a game to its end through the endpoints and checks the result for every seat and the 409 on later calls (`Table_Tests`).

**Absent players** (the design of 2026-11-29, no skipping):
- `SeatPresence` (in memory): a seat is present while an event stream is open, and for the set time after it last did anything or its stream closed (`Tables:AbsentAfterMinutes`, default 5; after a restart every seat gets the full time again). The table is told when a seat connects or disconnects.
- A seat record can be vacant: its token is empty (so no token works) and it holds a claim code. `POST /api/tables/{id}/handover {seat}`: a player can hand over their own seat at any time; another seat can hand over a seat whose player has been away for the set time (409 before that, and never while the player is connected); a vacant seat can be handed over again for a fresh link (the old one stops working). `POST /api/tables/{id}/claim {code, name}` (no token) gives a vacant seat to whoever has the link, once, with a new token. The seat keeps its spirit and the game state; the table simply waits for a vacant seat, nothing is done for it. The record is changed under the game's own lock (`MultiGameHost.UpdateRecordAsync`) and watchers are told.
- Client: the seat row shows away time (from 30 seconds) and "(waiting for a new player)"; when the table is waiting for a seat that is vacant or has been away for the set time the player gets "Wait" or "Hand the seat over" (wait hides it for that seat); a leaving player uses the menu item "Leave: hand my seat over" and is shown the claim link to give away; `#/table/<id>/claim/<code>` asks for a name and takes the seat; a player whose seat was handed over is told and sent to the start. A race found with `npm run smoke`: the server's change event can reach a leaving player before the answer to their own handover, so the page marks itself as leaving before it calls.
- Tests: `Absent_Tests` (9): leaving, the new player gets the game as it was and can play on, not before the time and never while connected, away times in the view, a vacant seat handed over again kills the old link, bad claims and seats, watchers told, the table waits for a vacant seat. `npm run smoke` now also hands a seat over and has a third browser claim it.

## 2026-11-29 13:05 (more tests over the API; a gap they found)

`TableScenarios_Tests` (6): picks built on an older version still commit when they fit (the engine matches them again by text, so no 409); a pick that no longer fits is rejected with its position and why, nothing changes, and the other seat's commits since are reported; a seat that cannot act in the step is refused cleanly; a server that restarts (a second server over the same games directory) carries on the table, including picks built before the restart; every commit is pushed to every seat in order and both seats end on the same revision; a stream that drops and comes back is told the state on arrival and so misses nothing.
- **A gap found:** the rejection's "what the others did since" was always empty over the API. The engine keeps its list of commits in memory only, and each call loads the game afresh. It is now built from the table log, which is saved. A commit that logged nothing was invisible, so each commit now also records what the spirit chose to do (`CommittedAction.Action`: the action's title, or "Done") as the first line of its log; the client shows it with the spirit's name.
- Not tested over the API: a dropped action (an action waiting for another spirit whose answer no longer fits). It needs a particular arrangement of two spirits and is covered by the engine tests (`SpanningActions_Tests`, the powers and the Invader-phase mods played both ways).

## 2026-11-29 14:14 (decision: a player sees only their own spirit panel)

At a table the side column shows only the player's own spirit panel (`GameScreen`); the other spirits' presence, tokens and cards in play are still on the island, and their hands were already hidden by the server. This replaces the earlier choice (read-only panels for the other spirits, hidden hands). `npm run smoke` checks that each browser shows its own spirit's panel and not the other's. A power that targets another spirit is still chosen from the decision's buttons.

## 2026-11-29 15:02 (drag and drop at a table works again)

Two drags that worked in a solo game did not at a table: a power card onto a land, and a growth action onto the spirit. Cause: the solo game offers each power and growth action together with what it could target (`TargetedAction`, the "act" option), and the drags are built on those; the table's menu only listed the actions by name. Done:
- Engine: `MultiplayerGame.CombinedMenuAsync(spirit, menu)` gives the menu with each Fast or Slow power once for every land or spirit it could target, and each Growth action with the spirit itself (`Spirit.GetCombinedActionMenu`, which solo already used); `StepAsync` and `SubmitAsync` take an optional `target` (a pending action already carried one) so a power chosen with its target does not ask for it. Tests in `SteppedActions_Tests` (the Boon offered for each spirit, chosen with a target, the same as giving the target as the first pick; a target that is not there is rejected).
- Web server: `MenuView.Decision` (the menu as a decision whose options are the acts, with their targets, in the solo shape) and `MenuView.Acts` (each option's action name and target to send); `StepRequest.Target` and `SubmitRequest.Target`. Tests in `Table_Tests` (growth actions target the spirit growing; a Fast power is offered with its lands and chosen with one; a bad target is rejected).
- Client (`table.ts`): the menu decision uses the acts, so the island, the spirit panel and the decision panel behave as in solo; a choice made with a target is sent with it, and the trail shows "action => target".
- Checked in Chrome with `npm run drag` (`scripts/table-drag.mjs`), every drag of the solo client that a table uses: a growth action (Place Presence) dropped on the spirit badge; the presence it places dragged from the track onto a land; a card dragged from the hand onto In play while playing cards; Bo's Guard the Healing Land dropped on a land in the Fast step. All four work. The web suite (226) and the multiplayer engine tests (583) pass.
- A player sees only their own spirit panel, so a power that targets another spirit is still chosen from the decision's buttons (there is no badge for the other spirit to drop it on).
- Build note: I built in Release (`dotnet build -c Release`) because a server of the author's was running from the Debug build and locks its files.

## 2026-11-29 16:33 (several seats in tabs of one browser)

The author wanted to play two spirits in two tabs of the same browser, but both tabs went to the same seat: the browser kept one seat per table in localStorage, which every tab shares. Now (`tables.ts`):
- The browser keeps every seat it holds at a table (a list per table; seats saved the old way are read as a list of one).
- Which seat a tab plays is kept per tab in sessionStorage, so a refreshed tab goes back to its own seat. A tab plays a seat only once it has chosen or taken it: a tab that opens a table where the browser holds seats asks "Play your seat in this tab?" / "Which of your seats does this tab play?", and still offers a free seat.
- The seat list marks a seat played in another tab of this browser; a tab can let go of its seat to take another ("use this tab for another seat"), and at a started table the menu has "Play another of my seats in this tab". "Your tables" on the start screen lists each seat and opens the table as that seat.
- Leaving or losing a seat forgets that seat only (by its token).
- Checked in Chrome with `npm run tabs` (`scripts/table-tabs.mjs`): two tabs of one browser make and join a table, play Ann and Bo, keep them after a refresh, and one tab switches to the other seat. `npm run smoke` and `npm run drag` still pass.

## 2026-11-29 16:46 (playing the cards starts by itself)

The author asked why each player had to click "Play cards" after Growth. A step with one thing to do and no choice about doing it now starts by itself in the client (`table.ts`, `STARTS_BY_ITSELF`): playing the cards, ending Growth when that asks something, and a time-passes prompt. The player sees the first decision ("Play power card") at once, as in a solo game. It starts once per table version, so Undo from its first decision leaves the button. `npm run drag` now fails if "Play your cards" stays waiting for a click; it and `npm run smoke` pass. The Invader phase still has seat 0 start each Invader action with a click.

## 2026-11-29 16:54 (the Invader phase runs by itself)

Decided with the author: the Invader phase runs by itself. It is done on the server (`TableService.RunInvaderPhaseAsync`), so it does not depend on seat 0 having the table open: whenever any call (a look, a submit, an answer) finds the game in the Invader phase, the server resolves its actions one after another as seat 0, and ends the phase, until an action needs a decision. A decision of seat 0's own leaves that action in seat 0's menu, and the client starts it by itself (`STARTS_BY_ITSELF` now includes Invaders), so seat 0 sees the decision; another spirit's decision goes to its side channel as before, and the phase goes on once it is answered. Test: `TheInvaderPhase_RunsByItself_NobodyStartsItsActions` (two seats do the least through Growth and Fast, never send an Invader action, and the game is past the phase with its lines in the log). `npm run smoke` no longer sees the Invader step (it passes too quickly), so it checks that the round went past Fast or into a second round; it now ends Fast and Slow with Done, because the first options there are powers offered once for every land they could target.

## 2026-11-29 17:24 (an engine bug the random games found after the Invader change)

With the Invader phase run by the server, one random game (2 seats, seed 2: Serpent + Wounded Waters) sometimes failed: loading the game threw "Index was outside the bounds of the array". Wounded Waters Bleeding grows a third Growth option when it claims a healing card, and `Spirit.RestoreFromJson` restored the growth track (with "option 3 used") before the spirit's own state that adds the option back. It happened only sometimes because the random test asks both seats at once, so which call ran the Invader phase first varied. Fixed on `main` (`362617d0`): a spirit's own state is now restored before its growth track and its used innates (so a used innate also resolves against the innates the spirit has then); solo test `RoundTrips_WoundedWatersBleeding_WithItsThirdGrowthOptionUsed` fails without the fix; all 1819 engine tests pass. This branch was rebased onto it; the random games passed three runs in a row and the Web suite (227) passes.

## 2026-11-29 20:06 (a played card shows where it went; other spirits' badges as drop sites)

1. **A card played did not show in In play.** At a table an action is built pick by pick against the newest game and applied only when it is submitted, and playing the cards is one action (it ends with Done or when the plays run out), so the screen kept showing the game as it was. Now each step that stops at the next pick also sends a preview: the game as the picks so far leave it (`MultiplayerGame.StepReachedADecision`, raised while the dry run is stopped at that decision, before it is undone; `StepView.Preview`, built the same way as a seat's view, so other hands stay hidden). The client shows the preview while an action is being built (`table.ts`), so a card played appears in play, a token moved appears where it went, and so on; nothing is applied until the action is submitted. Test: `AStep_ShowsTheGameAsThePicksSoFarLeaveIt_WhileNothingIsApplied` (Lightning, two plays).
2. **Other spirits' badges.** A player sees only their own spirit panel, so a power that targets another spirit had nowhere to be dropped. When something in the current choice can target other spirits, their badges are drawn to the right of the player's own (the player's badge moves left to make room); each is a drop site, shows the ring while a power that can target it is held over it, and has "Use here" once that power is picked (`SpiritPanel.otherSpirits`, `GameScreen`).
Checked in Chrome with `npm run targets` (`scripts/table-targets.mjs`): Lightning's first card shows in play while the second is still to choose; River's Boon of Vigor puts Lightning's badge beside River's, marks it while held over it, and is used when dropped on it. `npm run smoke`, `drag` and `tabs` still pass.
