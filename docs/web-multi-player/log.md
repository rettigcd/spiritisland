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

## 2026-12-05 07:33 (start screen in two tabs; a name is needed to make a table)

Asked for by the author. The start screen has a "Solo" tab (new game, saved games) and a "Multi-player" tab ("Play with others", "Your tables"); Solo the first time, then whichever was used last (`localStorage` `si:lobby-tab`). Making a table needs a name: the button stays disabled for an empty or all-spaces name, a line under it says why, and the submit refuses it too (the server already refused a blank name). The disabled button was in the code before this, so how the author got past it is not known. The Chrome scripts now open the Multi-player tab first, and `npm run smoke` checks that no table can be made without a name; smoke, drag, tabs and targets pass.

## 2026-12-05 07:44 (table page cleanup: no "use this tab for another seat")

Asked for by the author: the "use this tab for another seat" link was removed from the table page. It only changed which seat the tab played; opening the table in a new tab already offers the same choices. The menu item "Play another of my seats in this tab" on the game screen is still there.

## 2026-12-05 07:51 (table page: the seat link is a button on your own seat line)

Asked for by the author: the "Your seat on another device" panel took too much room and was not tied to the seat. It is replaced by a small button, "Play on another device", at the end of the player's own line in the seat list; it copies the seat link ("Link copied") and its tooltip says what it does and to keep it private. (The old panel also shared its "Copied" state with the invite button; they are separate now.) `npm run smoke` checks the button is on the player's own line only. The in-game menu item is still called "Copy my seat link".

## 2026-12-05 07:58 (the server took about 20 seconds to stop)

The author saw "Application is shutting down..." for a long time after Ctrl+C. The event streams of open table pages never end by themselves, and a stopping server waits for requests in progress. The stream now also ends when `ApplicationStopping` fires (`EventEndpoints`); the browser opens it again when the server is back. Test: `AnOpenStream_Ends_WhenTheServerStartsToStop` (fails without the fix). The Web suite passes (229). Not timed against a real Ctrl+C.

## 2026-12-05 08:01 (table page: inviting is a button on the free seat lines)

Asked for by the author: the Invite panel had the same problem as the seat-link panel. It is replaced by an "Invite a player" button on each free seat line, shown to players who hold a seat; it copies the table's link. There is one link for the table, whichever line's button is used, and whoever opens it gets the first free seat. `npm run smoke` and `tabs` pass.

## 2026-12-05 08:15 (each player chooses their own board)

Decided with the author. This replaces the creator's per-seat board dropdowns and "Random boards" checkbox.
- A seat holds its board with its spirit (`LobbySeat.Board`); `PUT /api/lobbies/{id}/board` is the player's own choice. Seat lines show the board.
- Optimistic: nothing is reserved while a player is choosing. The check is made when the choice arrives (calls on one lobby run one at a time). A board another seat holds is refused with 409 and the boards still free (`BoardTakenView`); the player keeps what they had, and the page shows the free boards as buttons. Taken boards are also disabled in the dropdown.
- "Random" is never refused and never needs choosing again: it is only drawn when the game starts, from the boards no seat chose, with no two the same.
- The game cannot start until every seat has a player, a spirit and a board.
- Choosing a board says which board the spirit starts on, not where it sits: the island's layout still follows seat order.
- Tests (`Lobby_Tests`): own choices; a taken board and choosing again; four players asking for one board at once (one gets it); random draws over 12 seeds; unknown board, and leaving frees a board. `npm run smoke` forces a taken board and picks from the offered list. Web suite 231; smoke, drag, tabs and targets pass.

## 2026-12-05 08:39 (the creator can remove a player; shrinking a table)

Decided with the author: the creator can remove a player, before the game starts.
- `POST /api/lobbies/{id}/remove` (creator only; not themselves): the seat is free again, with its spirit and board, and the old token belongs to no seat. The removed player's page says "The creator removed you from this table" and they can join again with the link (there is no ban). Once the game has started nobody is removed; handing a seat over is what applies then.
- Making a table smaller is refused only when there are more players than seats. Otherwise free seats are dropped wherever they are and the players after a gap move down, keeping token, name, spirit and board (before, only free seats at the end could go). The Players dropdown disables counts below the number of players.
- Because a seat's number can change, a tab now remembers its seat by its token (`tables.ts`), and the table screen keeps the numbers of the seats this browser holds in step. Overlapping refreshes of that screen are now ordered: a slower, older one could show a player who had just joined as not seated.
- Tests: `Lobby_Tests` (shrinking closes gaps; removing; nobody removed after the start); `npm run smoke` adds a third player, checks that 2 is disabled, removes them and shrinks. Web suite 234; smoke, drag, tabs and targets pass.

## 2026-12-05 09:09 (five changes to the table page)

Asked for by the author, one commit each:
1. A seat starts with a Random board; "(choose a board)" is gone. A seat with no choice is Random, so boards no longer hold up the start.
2. The seed box is labelled "Seed" and says "random if empty" inside.
3. Command the Beasts is on for a new table (tables already made keep their setting; solo is unchanged).
4. Settings are two columns, labels then inputs.
5. The creator's start button reads "Waiting on Players" until it can be pressed. The line other players see now says the creator starts "when everybody has a spirit" (boards are no longer needed).
Web suite 236; smoke, drag, tabs and targets pass.

## 2026-12-05 09:14 (table settings: label and input on one line, not columns)

Corrected by the author: no label column. Each setting's input follows its label on the same line and takes the width that is left, never more, so it fits a phone. `npm run narrow` (`scripts/table-narrow.mjs`) opens the table page 360 px wide with a long name and the longest adversary, and fails if anything is wider than the screen or an input is not on its label's line. It and `smoke` pass.

## 2026-12-05 09:20 (the seat list: one line a seat)

Asked for by the author: the seats are not indented; everything about a seat is on one line; "random board" is not shown; a chosen board shows only its letter. Where the line is too long the spirit's name is shortened first, then the player's (the whole of each is in its tooltip). On a phone (480 px or less) the text is smaller and the buttons read "Invite" and "Device"; even so, a long spirit name does not fit at 360 px and is cut off. `npm run narrow` now also checks each seat is one line and not indented; narrow, smoke and tabs pass.

## 2026-12-05 09:24 (seat list keeps its font size)

The author wants the original font size on phones too: the smaller text is removed (the short button labels and tighter spacing stay). Long names are cut off more as a result; how to shorten the line is to be worked out with the author later.

## 2026-12-05 09:25 (seat buttons keep their full labels)

The author asked for the old button labels back for now ("Invite a player", "Play on another device", on phones too); shortening them is to be worked out with the author later. On a phone the name and spirit are cut off more because of it.

## 2026-12-05 09:37 (reading a table while it is saved)

The browser smoke test got one 500: a request read a game file (a check of a seat's token, which does not hold the game's lock) while another was saving it. Reads and saves of a table's or lobby's file now take turns (`SharedFile`). This relies on there being one server process. A test reads and saves one table at once.

## 2026-12-05 09:44 (seat line: an asterisk marks your seat)

At the author's request: "(you)" is now a coloured asterisk after the name, and the "creator" and "yours, in another tab" labels are gone.

## 2026-12-05 09:47 (seat line: the name is never shortened)

At the author's request the player's name and asterisk are always shown whole; only the spirit's name is cut off. A very long name on a phone can push the line past the screen's edge.

## 2026-12-05 09:50 (settings and seats on one card)

At the author's request: one card, in the order Adversary (and Level), Command the Beasts, Seed, a "Players" heading, "# of Players", the seats, Start. Players other than the creator see only the "Players" heading and the seats. The card is where the seats were, above "Your spirit and board".

## 2026-12-05 09:55 (waiting is a message, not a greyed-out button)

The author could not tell whether "Waiting on Players" was a button. It is now plain text, and the "Start the game" button appears only once the game can start. A space separates either from the seats.

## 2026-12-05 09:58 (everybody sees the settings)

At the author's request, players other than the creator see the adversary and level, Command the Beasts and the seed, read-only, so they know what game they are joining.

## 2026-12-05 10:07 (several aspects, as checkboxes)

At the author's request a spirit can take several aspects: checkboxes under the spirit, with no label. Two that replace the same thing cannot be taken together (the box is disabled, and the server refuses it), going by each aspect's `Replaces`; a test builds every other combination. `GameBuilder.AspectFor` was added so the web can ask.

## 2026-12-05 10:13 (rotate the board)

At the author's request, a button at the board's top left turns it 90 degrees clockwise. It is the viewer's own view only (kept per browser tab, in session storage); the game does not change. Positions are turned rather than the picture, so tokens and names stay upright. The board is shared with the solo game, which has the button too.

## 2026-12-05 11:32 (seats as squares)

At the author's request: the number of players is a small dropdown beside the "Players" heading, and each seat is a square (four across on a phone) with the name on top, the spirit's picture in the middle (full name in its tooltip) and "Board X" underneath. Your own has a phone icon (play on another device), the creator has an X on other players' squares (with a confirmation), and a free seat has "Invite a player". This replaces the one-line-per-seat list.

## 2026-12-05 11:42 (the whole seat is the button)

At the author's request: the whole square does the seat's action (play on another device, invite, or remove with its confirmation), the icon is in the top right corner, and the spirit's picture is nearly twice as large, with the name and board written a little over it.

## 2026-12-05 11:47 (seat name at the top; one tooltip)

At the author's request the name is at the very top of the square, and hovering anywhere on a seat shows what clicking it does. The spirit's picture no longer has a tooltip of its own, so its name is not shown on the seat.

## 2026-12-05 11:53 (player count right-aligned)

At the author's request the number in the player count dropdown is right-aligned.

## 2026-12-05 14:43 (phase bar)

At the author's design, the "Step: ..." line on the table's game screen is now a bar of five sections (Growth, Fast, Invader, Slow, Time Passes), with the MAUI app's phase pictures behind Growth, Fast and Slow. Only the current phase has lines, one a player in seat order: middle while busy, right once done; yours blue, others gray; away or handed-over seats dashed amber. All lines are in the middle during the Invader phase. The "You are done: waiting for ..." text is gone.

## 2026-12-05 14:48 (phase bar without words)

At the author's request the phase names are gone from the bar, which they made too tall; each section's name is in its tooltip.

## 2026-12-05 15:01 (picking something up no longer moves the island)

The author saw the island move while dragging a growth option: the hint above it (with its Cancel button) could be taller than the space kept for it. The strip now has a fixed height and the hint one line, cut off with an ellipsis where there is no room.

## 2026-12-05 15:45 (island and choices separate, full width, adjustable)

The author's list, item 1. The island now takes all the width the right column leaves and fits itself into its box; the choices under it scroll by themselves. The boundary between the left and right columns and the one between the island and the choices can be dragged (sizes remembered by the browser). On a phone (900px and under) everything scrolls in one column with the island held at the top.

Guesses to review: the choices stay under the island (not a column of their own); the island is 45% of the height on a phone and 220px of choices is the default on a desktop; with several boards focused, neighbouring boards now show in whatever spare room the box has.

## 2026-12-05 15:47 (pan and zoom the island)

Item 2. Drag the board's background to move it; the mouse wheel or two fingers zoom (0.5x to 6x). A "Fit" button appears once it has been moved and puts it back. A drag that pans does not choose what was under it, and dragging a movable token still moves the token.

Guesses to review: no +/- buttons (so there is no keyboard way to zoom); the view is not remembered, and starts again when the board is rotated or another board is chosen from the menu; it is kept across decisions.

## 2026-12-05 15:48 (fear in the status line)

Item 3. The status line now shows the fear pool, "Earned N" (cards earned and waiting for the Invader phase) and "Terror 1 (3 cards to 2)": how many more cards must be earned before the terror level rises (at level 3, "to victory"). All of it is public information.

Guess to review: "earned" means the cards waiting face down, not cards already revealed this game; the cards themselves are not listed (they are face down until the Invader phase).

## 2026-12-05 15:50 (power card pop-up laid out like the card)

Item 4. The pop-up for a power card (hover, long press or right-click) is now shaped like the printed card: cost and name on top, elements down the left, a Speed / Range / Target band, then the text; red frame for fast, blue for slow. As asked, no new place on the screen for cards.

Guesses to review: there is no artwork (the web app has none), so that area is a plain tinted band; no Minor / Major / unique label (the server does not send the card's type); innate powers' pop-ups and the choice buttons' plain tooltips are unchanged.

## 2026-12-05 16:05 (engine fix found while testing: All Things Weaken)

A random-play test hit a crash: with the All Things Weaken blight card, blight going back onto the card was treated like blight added to a land, and the card is not a land. Fixed with a test in the solo engine tests (commit "Fix: All Things Weaken ..."). All engine tests pass.

To review: by the project's rule engine fixes go to `main` and the web branch is rebased. The branch is already pushed and the author was away, so it was left as a commit of its own on `web-multi-player`; cherry-pick it to `main` when convenient.

## 2026-12-05 16:05 (piece moves are back in the log)

Item 5, first half. The log again shows pieces moving and being replaced (the engine files these as detail, which the web had filtered out). A move line also carries the piece, where from and where to; an explore, build or ravage line carries the land: the animations will use these. The log keeps 600 lines (was 300) and a table is sent the last 300 (was 150), since moves fill it faster. The "since you last looked" notice after a rejected action leaves moves out.

Guesses to review: damage and other adjustments to a piece (HumanAdjustment) are still left out; pieces that are added or destroyed have no log line of their own (the engine writes none).

## 2026-12-05 16:32 (moves and invader actions are animated)

Item 5, second half. When the board changes, a piece that went from one land to another slides there, a piece that arrived is ringed, one that went away shrinks out, and a land the invaders explored (amber), built in (purple) or ravaged (red) flashes, one land after another. This covers other players' moves and the Invader phase. Which pieces moved comes from the log; a loss and a gain of the same piece in neighbouring lands is also read as a move (an action still being built logs nothing). Nothing is animated on first opening a game, with reduced motion asked for, or (apart from the invader flashes) when more than 40 things changed at once.

Seen in a browser: arrivals, departures, explore and build flashes, and (by altering one server reply in a test browser) a slide. Not seen: a ravage flash, or a move made by a real power.

Guesses to review: the timings (0.7s a move, 0.35s between invader lands) and colours; your own moves are animated too; destroyed pieces just shrink out, with nothing to say why.

## 2026-12-05 16:50 (the move hint floats over the island)

At the author's request the strip above the board is no longer a space of its own: the island uses it too. It shows nothing until there is a hint, which then has a half-transparent white background (with dark blue text in either theme).

## 2026-12-05 16:53 (menu says Lobby)

At the author's request the game menu's "Games" item is now "Lobby". The solo game has the same menu, so it says "Lobby" there too.

## 2026-12-05 17:07 (builds, explores and invader actions one at a time)

At the author's request: a built town or city grows out of an invader already in its land; an explorer comes from a town or city (in its land or a neighbouring one), otherwise from the neighbouring ocean; what the invaders do is shown one land's action after another, a piece staying off its land until it gets there. The game menu has "Animation speed: slow / normal / fast / off" (each click goes to the next; remembered by the browser). Normal is 0.9s an invader action and 0.7s a piece; slow doubles and fast halves them.

Guesses to review: of several possible sources the first found is used, preferring a city to a town; the explorer's source is worked out by the client from the board, not told by the engine, so with special rules it may not be the real one; pieces still on their way cannot be clicked; the speed also governs players' moves.

## 2026-12-06 10:12 (options dialog)

At the author's request "Animation speed" and "Land backgrounds" are out of the hamburger menu and in an Options dialog (menu item "Options"): each is a drop-down, saved by the browser as before. The menu keeps the rest, including the sound for questions.

Guess to review: the sound setting stayed in the menu (only the two named were moved).

## 2026-12-06 10:22 (options dialog close mark)

At the author's request the Options dialog's Close button is an X with no border or background (it dims until hovered), so it reads as part of the dialog. The log dialog still has its Close button.

## 2026-12-06 10:34 (animation times)

At the author's request the speeds were shifted. Fast is what Normal was, Normal is what Slow was, and Slow is twice that: a piece 0.7 / 1.4 / 2.8 s, one land's invader action 0.9 / 1.8 / 3.6 s, and the gap between simultaneous moves 0.09 / 0.18 / 0.36 s (fast / normal / slow). They are in `TIMES` in `animationSpeed.ts`, replacing the single multiplier.

## 2026-12-06 10:46 (piece counts drawn on top)

At the author's request the stack counts (x2) are written in a layer above every piece, border and highlight, so nothing covers them or cuts them off at a land's edge. Health badges (the letters on invaders and dahan) stayed where they were: only the counts were asked for.

## 2026-12-06 10:55 (piece counts as chips)

A new option, "Piece counts" in the Options dialog: Numbers (x2, as before) or Chips. A stack of pieces is drawn as one piece standing on poker chips seen from a little above: red chips at the bottom, then white, as wide as the piece's picture and 7% of that thick, with marks round the rim. Each red chip is 5 more pieces and each white 1 more, on top of the piece itself.

Guesses to review: the piece counts as the first one, so 1 piece has no chips, 2 have one white, 6 have one red, 7 one red and one white (if you meant the chips to add up to the whole count, it is a one-line change in `chipsFor`); the chips are written under the piece's picture, in the same top layer as the numbers, so they are not covered by borders, but a piece's chips can be over a neighbouring piece below it; there are at most 4 whites, so a big stack shows its size by its height.

## 2026-12-06 11:06 (chips under their pieces)

The author's correction to the chips: they are drawn below the piece they count, so it looks to stand on them (the top face of the top chip is 0.34 of the piece's size below its middle, the same for every piece), and explorers' chips are half the width of their picture to fit the narrow base. To get the order right the pieces now have a layer of their own above a layer of all the chips, above all the lands. So chips and pieces are covered by a land's border, as the pieces always were, and no longer by a neighbouring land's fill.

Guess to review: 0.34 and 0.5 were worked out from the author's picture; other pieces (towns, cities, dahan, beasts) use the full width.

## 2026-12-06 11:08 (chips a pixel thicker)

At the author's request each chip is 1 screen pixel thicker than before (7% of the piece's size, plus 1 pixel at whatever zoom the island is shown).

## 2026-12-06 11:12 (pieces drawn top to bottom)

At the author's request all pieces are now drawn in order of how high they are on the screen (every land together, not land by land), so where two overlap the lower one is on top and looks nearer. This follows the board's rotation (it is the position on the screen that counts).

## 2026-12-06 12:52 (borders moved down)

At the author's request the borders are drawn straight after the lands and before the chips and pieces (they were above the pieces). Pieces, chips and everything else are therefore never crossed by a border line; the highlights, animations and counts were already above them. Order now: lands, borders, chips, pieces, highlights, drop target, animations, counts, arrow, dragged piece.

## 2026-12-06 12:58 (blight picture smaller)

At the author's request the blight token's picture is drawn at 75% of its size (`PICTURE_SCALE` in Island.tsx, which can hold other pieces). The ring round a piece, which is also its click and drag area, and the badges keep their full size.

## 2026-12-06 13:02 (Command the Beasts in solo)

At the author's request the solo form has a Command the Beasts checkbox, checked to begin with, and the game is set up with it (a fear deck with one more level-2 card, and the beast powers). The setting is kept with the game and is part of the setup the server reports, so "Replay game" starts the same game. The API's request has it too (`CommandTheBeasts`, off if not given, so existing callers keep what they had).

Guess to review: the choice is not remembered between visits; it is checked every time.

## 2026-12-06 15:25 (notices that must be acknowledged)

At the author's request a fear card coming up, the island being blighted and a Command the Beasts card are each shown in a dialog that stays until the player presses OK (Escape or a click outside do not close it). The server marks those log lines with a `notice` (title and text); the client shows them one at a time, in order, with "N more" when others wait. They wait until the animations on the island are over.

Which notices were acknowledged is kept by the browser per player and game, so one that arrives while a player is away is shown when they come back. A game seen for the first time in a browser shows nothing for what already happened; that is only marked as read. At a table every player has to acknowledge their own; nothing stops the game for those who have not.

Not seen in a real game: the dialog was tested with notices added to a server reply, and the server's marking is tested for Command the Beasts only (the fear and blight cards need a game that gets there). Guesses to review: the titles ("Fear card: <name>", "The island is blighted: <name>", "Command the Beasts") and that a fear card shows the text of every terror level when it is not yet known which applies.

## 2026-12-06 15:35 (fear card notice names its terror level)

At the author's request the fear card notice's title carries the terror level that applies ("Fear card: <name> (Terror Level 2)") and its text is that level's alone, not "2 : ..." and not the other levels. Only a card flipped without a known level (not expected in play) still lists all three. This also corrects the entry above: it said the dialog might show every level, which is not the normal case.

## 2026-12-06 15:37 (notices before the moves)

At the author's request a notice is read before the pieces move. While one is waiting the island keeps showing the board (and the log) as it was before; when the last one is acknowledged it shows the new board and plays the moves. (Before, the notice waited for the animations.) The rest of the screen, such as the status line, is already up to date behind the dialog.

Guess to review: the board is held for every kind of notice, including Command the Beasts, so a notice and its moves are always in that order.

## 2026-12-06 17:15 (a destroyed piece and a built one are not a move)

Bug (reported by the author): a town destroyed in a ravage and a town built in the next land were animated as the town sliding. The island pairs a loss in one land with a gain of the same piece in a neighbouring one as a move, a guess meant for the player's own moves (which log nothing until committed). It now does that only when there are no new log lines; with log lines, only the moves the log names are moves, and a ravage plus a build next door is a piece vanishing and a piece being built. The checks for this (and for the rest of src/changes.ts) are in `npm run changes`.

## 2026-12-06 18:01 (explorers come from where the log says)

At the author's request the explore log line names where the Explorer came from: "E2: Explorer (from E0)" (the engine, on main: the Ocean next to the land, or a land with a Town or City, which can be the land itself; if several can, the first by label). The web log line carries that source, and the island now draws the Explorer coming from it instead of working it out (it still does its own guess for a game whose log has no source). Tested: on a coast with no towns every explorer is "from" the ocean, in the engine and as the web log line; the island's choice of source is in `npm run changes`.

Guess to review: when several lands could be the source the first by label is named (so an ocean beats a town on a coast, as the label A0 sorts first); the engine picks no source "at random" as the rules do not care.

## 2026-12-06 18:28 (element choices in a floating window)

At the author's request a choice of an element (Lure's growth, and any other that is only elements) shows a small window over the island: a title with the prompt and a row of the elements offered, in the game's own order (sun, moon, fire, air, water, earth, plant, animal, then "any"), each its picture with its name on hover. The window does not block the game and is 30% see-through; it can be moved by its title (and stays where it was left for the next such choice). An element is chosen by a click or by dragging it onto the spirit's badge (the badge outlines when it will take it); dropped anywhere else it is not chosen. The server marks these options (`element` kind, with the element's name); an element that stands for a choice of several is not shown. The choice's own buttons below stay as another way to choose. The test is `npm run elements`.

Guesses to review: the order is the game's (earth before plant), not the one I first suggested; the window has no close button (the choice must be made); on a phone it starts over the island and can be moved like anywhere else.

## 2026-12-06 18:56 (minor and major decks on the spirit panel)

At the author's request the Minor and Major power card decks are on the spirit's panel (the viewer's own), just above the card areas, drawn from the Maui app's card-back pictures as a small stack (three offset copies with a shadow, so it looks like a deck on the table). They are always there. While the game asks "Which type do you wish to draw" they get the orange dashed ring used for things that can be picked and can be clicked, or dragged onto the spirit's panel, anywhere on it (the panel outlines in green while a deck is over it); dropped elsewhere nothing is chosen. The server marks those options (`deck` kind, Minor or Major). The choice's own buttons below stay as another way. The test is `npm run decks`.

Guesses to review: the pictures are only 72 by 100 pixels, so they are shown at that size and look soft on a high-density screen; no card counts on the decks; the stack's offsets and shadow are my eye's choice.

## 2026-12-06 19:46 (rotate buttons turn by a chosen step, both ways)

At the author's request the board's rotation is no longer in quarter turns: there is a clockwise and a counter-clockwise button, and each press turns the board by the step set in Options ("Rotate buttons turn the board": 30, 60 or 90 degrees, 60 to begin with, remembered by the browser). The turn is kept for the tab, in degrees (so a tab that was already open starts unturned). Only positions are turned, so pieces and names stay upright; the terrain pictures stay as they are.

Guesses to review: the board is drawn a little smaller between right angles (the rotated island needs a larger box); the counter-clockwise button is on the left of the clockwise one.

## 2026-12-06 20:28 (rotate buttons swapped)

At the author's request the clockwise rotate button is now on the left and the counter-clockwise one to its right (they were the other way round).

## 2026-12-06 20:36 (decks moved to the island area)

The author did not like the decks taking vertical room in the spirit panel. They now float over the island's box, bottom left to begin with. Until the game asks which deck to draw from, a deck can be dragged anywhere in that box and stays where it was left (remembered by the browser, kept inside the box as it is resized). While it asks they cannot be moved: they are ringed and work as before (click, or drag onto the spirit's panel; dropped elsewhere nothing happens).

Guess to review: the decks can hide pieces beneath them, which is why they can be moved; they stand over the board, above the pieces and borders.

## 2026-12-06 20:50 (decks only drop on the card areas)

At the author's request a deck dragged to be drawn is only taken by one of the spirit's card areas (In play, Hand, Discard, and the draw area when it shows), not by the whole spirit panel. The area outlines in green while the deck is over it.

## 2026-12-06 20:59 (growth part of the spirit panel folds)

At the author's request the growth part of the spirit panel (the growth actions and the two presence tracks; the elements row between them stays) folds away. Its title is a button with a chevron (right when folded, down when open); folded it reads just "Growth", open "Growth (pick N)". It is open for the Growth phase and folds by itself when the game moves on (at a table, when this spirit is done with the step); the player can click the title at any time to open or fold it, which lasts until the phase changes.

It does not get in the way of dragging: the growth actions and track slots are drag sources, so while the decision is about anything in this part (a growth action to choose, presence to place from a track, destroyed presence) it opens by itself and its title cannot be folded. The rest of the panel moves up when it folds; the badge and the card areas as drop targets are unaffected. The test is `npm run growth`.

Guess to review: it is judged by the game's phase, so at a table it folds when this spirit's Growth step is done rather than when every spirit is.

## 2026-12-06 21:00 (chevron after the title)

At the author's request the folding chevron comes after the Growth title instead of before it.

## 2026-12-06 21:06 (growth part stays open until the game leaves Growth)

Bug (reported by the author): at a table the growth part of the spirit panel folded while the player was still in the Growth phase. It had been told to fold as soon as that player's own spirit was done with its Growth step, which happens while the other players are still in Growth. It is now judged only by the game's phase, so it folds when everyone has moved on (this replaces the guess in the entry above). It also now counts presence being placed from a track (a "move" option with a track) as something that needs it open.

## 2026-12-06 22:20 (solo phase bar, menu tidy-up)

At the author's request: (1) a solo game shows the phase bar too (one blue line, the player's, in the current phase; Init counts as Growth, FastOrSlow as Fast). (2) The three "Show the whole island / Show board" menu items are gone; at a table with several boards the screen is always filled with the player's own board, in a solo game with the whole island (to review: there is now no way to look at another board's close-up). (3) "Sound for questions" moved from the menu to the Options dialog (table games only), as an On/Off drop-down like the other options. (4) The seat items of the menu (hand my seat over, play another seat, copy my seat link) sit between two separator lines; a solo game has none, so no lines.

## 2026-12-07 (card tooltips over the decks)

Bug: a power card's tooltip opened under the major / minor deck pictures when it reached over the island. The decks sat above the spirit panel (which holds the tooltip); they now sit at the same level and the panel, later in the page, is on top.

## 2026-12-07 (no stale page after a build)

The server sent no cache instructions for the static files, so a browser could keep using an old index.html (pointing at the old script) until a hard refresh. Now everything except /assets is sent with `Cache-Control: no-cache` (the browser asks each time and gets a quick "not modified" when nothing changed), and /assets (named from their content) are kept for a year as immutable.
