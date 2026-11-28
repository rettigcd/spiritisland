# Web multiplayer log

What has been done and decided, oldest first. The plan is `docs/web-multi-player/plan.md`, which holds only what is left.

## 2026-11-28 (step 1)

Game host: `MultiGameHost` loads a saved game for each call under the game's own lock, runs it in its own execution context, and saves it (`SpiritIsland.Web/Multi/`). Decision: nothing is held in memory between calls (the 2-minute rule compares the saved `AskedAt` with the clock, so no timer is lost by unloading). Tested: restart, unknown ids, one call at a time per game, four games at once equal to the same games alone.

## 2026-11-28 (steps 2 and 3)

Lobby: `LobbyService` and `/api/lobbies` (create, get, join, leave, spirit, settings, start), seats identified by a secret token in `X-Seat-Token`; starting builds the game with the lobby's id and tokens. Client: "Play with others", `TableScreen` at `#/table/<id>`, seats kept in `localStorage` (`tables.ts`). Not yet tried in a browser.

## 2026-11-28 (steps 4 and 5, server)

Table endpoints: `GET /api/tables/{id}` (view), `GET .../static`, `POST .../step`, `.../submit`, `.../answer`, every call with the seat token (`TableService`, `TableEndpoints`, `TableViews`). Each seat's view hides the other spirits' hands and discards. Found while building: (1) the Time Passes prompt could not be answered with picks, so `MultiplayerGame.TimePassesAction` and `ActionKind.TimePasses` were added (test in `MultiplayerGame_Tests`); (2) two actions of a menu can have the same title (River's growth), so `MultiplayerGame.MenuTitles` numbers the repeats "[2]"; (3) after a step is undone the engine loads the game again, so card objects are new instances: compare titles, not references. `NextDecision` now carries the engine's `IDecision` so the web can show each option's target. A new game starts in the Init step; a spirit with no starting action waits for the others.

## 2026-11-28 (step 6, server)

Push: `ChangeHub` keeps, per lobby or game id, a one-slot channel for each watcher (a slow watcher sees only the newest revision). `MultiGameHost` and `LobbyService` publish after saving a changed game. Decision: the event carries no data, so each seat's view is still built in one place (`TableService`). SSE endpoints for lobbies (no token) and tables (seat token). The browser's `EventSource` cannot send headers, so the client will read the stream with `fetch`.

## 2026-11-28 (steps 6 to 8, client)

Client: `api/events.ts` (fetch-based event stream with back-off), `table.ts` (`useTable`: the same state/actions shape as the solo `useGame`, so `GameScreen` is reused), `TableBar.tsx` (step, done flags, waiting note, questions tray), `TablePlay.tsx`. Decisions: the step menu is shown as a decision whose options are the action names; the action and its picks are the trail the decision panel already shows; Undo steps back one pick and then to the menu; a Done pick is submitted at once. Known gap: no browser was available here, so none of the table screens has been tried; the logic is type-checked only.
