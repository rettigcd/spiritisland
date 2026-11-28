# Plan: multiplayer on the web

The engine (`MultiplayerGame`, see `docs/multi-player/plan.md`) is finished and on `main`. This plan puts it behind the web server and the browser client (`SpiritIsland.Web`, see `docs/WebClient-Plan.md` for the solo client it extends). This file holds only what is left to do: delete finished steps, and delete the file when it is empty.

## What the engine already gives the web

- `MultiplayerGame.AdvanceAsync(spirit)`: the spirit's menu (Init, Growth, Fast, Slow, Invaders for seat 0, TimePasses, Waiting, GameOver, Suspended).
- `StepAsync(spirit, action, picks)`: replays the picks and says what is needed next (own decision, another spirit's decision, or a bad pick). Nothing is applied.
- `SubmitAsync(spirit, checkpointVersion, action, picks)`: commits (Accepted), waits for another spirit (WaitingForAnotherSpirit), asks for more picks (Incomplete) or rejects with what the others committed since (`Since`).
- Side channel: `QuestionsFor(spirit)`, `AnswerAsync`, events `QuestionsChanged` and `ActionDropped`; a 2-minute timeout lets the owner answer for an absent spirit.
- `Save()` / `Load()` and `MultiplayerGameFile`; `PromptTimeout` and the Suspended menu.
- `Version`, `Step`, per-spirit done flags, `Lockstep.CanAct(seat)`.

## Decisions to make first (recommended answer in bold)

1. **Where the game is kept.** The solo oracle loads the game on every request and drops it afterwards. **Multiplayer does the same: each call takes the game's own lock, loads the saved game, applies the call, saves, and releases.** Any number of games run at the same time, each in its own execution context. The engine saves after every action, so nothing has to stay in memory; a small cache of recently used games can be added if measuring asks for it. The 2-minute rule needs no timer (the engine compares the saved `AskedAt` with the clock when asked), and the stepwise calls leave no prompt waiting, so an unloaded game loses nothing.
2. **Push transport.** **Server-sent events (one stream per game and seat), plain POST for everything the player does.** WebSockets only if SSE proves too limited.
3. **What a push carries.** **Only "the game is now at version N, seat S has K questions".** The client then fetches its own view. This keeps each seat's hidden information out of the stream.
4. **Identity.** **A secret seat token per player, no accounts.** The shared `X-Access-Token` stays as the outer door.
5. **Other spirits' hands.** Decide what a player may see of another spirit (hand, draw pile, discard). **Show what is on the table (presence, play, elements, energy); hide hands and decks.**
6. **Number of seats.** The engine needs as many boards as spirits. **2 to 4 to start**, matching the layouts in `GameBuilder`.

## Steps

Each step ends with tests passing and is committed on its own.

1. **Game host and storage.** Built: `SpiritIsland.Web/Multi/` (`MultiGameHost`, `MultiGameRecord`, `MultiGameFiles`, registered in `Program.cs`; games are in a `multi` folder beside the solo ones). `CreateAsync` builds a game and its seats; `RunAsync(id, call)` takes the game's lock, loads it, runs the call in its own execution context, saves it and releases. Tested in `MultiGameHost_Tests`: the saved seats, a call after a restart, an unknown or unsafe id, calls to one game one at a time, and four games at once from different threads each ending as the same game played alone (90 turns, into the second round).
   - Left: a load with a question waiting for another spirit; a question older than 2 minutes answered for after a load.
   - Left: measure a late-game load and save, and add a cache only if it matters.
2. **New-game setup and the lobby.** Built on the server: `Lobby.cs`, `LobbyService.cs`, `Endpoints/LobbyEndpoints.cs` (`/api/lobbies`: create, get, join, leave, spirit, settings, start; a seat is identified by its secret token in the `X-Seat-Token` header; the generated client types are updated). A lobby is a record with no engine: seats (2 to 4), adversary and level, seed, Command the Beasts. Seat 0 is the creator's. Each seat claims itself (name, token), picks a spirit (or "Random", resolved at start) and an aspect; only the creator changes the settings or starts; starting needs every seat taken with a spirit and builds the game with the lobby's id, seats and tokens (boards A, B, C, D by seat). Tested in `Lobby_Tests` (10).
   - Built in the client: "Play with others" on the start screen makes a table; `TableScreen.tsx` (address `#/table/<id>`) shows the invite link, the seats, joining, the spirit choice (taken spirits disabled, Random), the creator's settings and Start; it asks the server every 2 seconds until push is built. `tables.ts` keeps the seats this browser holds (token, seat, name) in `localStorage`, and the start screen lists "Your tables". It type-checks and builds; it has not been tried in a browser yet.
   - Left: aspects in the client (needs an endpoint listing each spirit's aspects; the server already takes one).
   - Left: choose the boards (today seat n gets the nth board) and set up a board order or random boards.
3. **Joining.** The invite link, claiming a seat and "Your tables" are built with step 2. Left:
   - Rejoin on another device: a seat code, or a link that carries the token.
   - Open: spectators (read-only, no hidden information), a replacement player taking a seat.
4. **Per-seat view.** Built: `TableService.ViewAsync` / `GET /api/tables/{id}` with the seat token (`TableView`: version, step, seats with done flags, the menu with the action names to send, the questions, the game as this seat may see it, the result). Other spirits' hands and discard piles are left out (`GameViewBuilder.Build(..., hideOthersCards)`); what is in play, energy, elements and presence are shown. Tested in `Table_Tests`.
   - Left: the waiting banner needs `WaitingOn` names in the client; the log (step 10); the per-seat view of the static data is the same for everybody (`GET /api/tables/{id}/static`).
5. **The action endpoints.** Built: `POST /api/tables/{id}/step`, `/submit`, `/answer` (`TableEndpoints`, `TableService`): a decision is sent with its options for the seat that decides and only its prompt for another spirit's; `Rejected` carries the failed pick, why, and what the others committed since. Needed two engine changes (tested): the Time Passes prompt can be answered with picks (`MultiplayerGame.TimePassesAction`), and repeated action titles are told apart as "title [2]" (`MultiplayerGame.MenuTitles`; River Surges' growth has repeated titles in different groups).
   - Left: options whose text is repeated inside one decision cannot be told apart by the picks (the engine matches the first); the solo client numbers them `[n]`.
6. **Server push.** Built on the server: `ChangeHub` and `EventEndpoints`: `GET /api/lobbies/{id}/events` (anybody) and `GET /api/tables/{id}/events` (seat token in the header) are server-sent event streams; a game or lobby that changed sends `event: changed` with a revision number, and a keep-alive line every 15 seconds. A watcher is told once on arrival so it fetches. Only a game that is different after a call (not one that was only looked at) is announced. Tested in `Events_Tests`. The client (`api/events.ts`) reads it with `fetch` (the browser's `EventSource` cannot send the token header), reconnects with a back-off and asks for its view on every event; the lobby screen and the table both use it (the lobby also asks every 30 seconds in case a change was missed).
7. **The client builds an action from picks.** Built: `table.ts` (`useTable`) gives the existing `GameScreen` a table's state: the menu of the step is shown as a decision, a pick is sent to `step`, and when the picks are the whole action (or the next decision is another spirit's) it is `submit`ted. A rejection says why and what the other spirits did meanwhile (`Since`). When another seat acts while an action is being built the server is asked again and a pick that no longer fits is dropped. `TableBar.tsx` shows the step, who is done and who it waits for. `TablePlay.tsx` is the screen for a seat; `TableScreen` shows it once the lobby has started. It type-checks and builds; it has not been tried in a browser, and the client logic has no tests (the client has no test setup).
   - Left: drag and drop and "act" options (a power with its target in one pick) are not used at a table: a power is picked from the menu, then its target from the decision. Highlight what changed on the board after a rejection.
8. **Side channels in the client.** Built: the questions tray in `TableBar.tsx` (a badge with a count, who asked, the prompt, one button per option, "an answer for X, who has taken too long"); the note while this seat's action waits for another spirit; the engine's 2-minute rule is used as the server gives it.
   - Left: tell the player a question arrived while the tab is in the background (page title, favicon, sound); a countdown to the 2-minute rule for the asker; show the Invader action in progress to everybody; the Suspended menu with a way to resume.
9. **Several boards on screen.**
   - The island view for 2, 3 and 4 boards, using the orientations `GameBuilder` chooses; check the layout, the flipped y, and spaces on different boards that touch.
   - Board labels (A, B, C) and an owner mark; zoom and pan, and a "centre on my board" button; rotate the island so the viewer's board is nearest (the solo plan's "Island rotation").
   - Each spirit's presence in its own hue, and the hues must differ; tokens of several spirits on one land stay readable.
   - Targets and highlights across boards; the badges of every spirit as drop sites for powers that target a spirit.
   - Boards G and H and any board-order choice in the lobby.
10. **The step and the log, for several players.**
    - The status bar shows the lockstep step and who is done.
    - The log names the spirit that did each thing and merges every spirit's lines in the order they were committed.
    - Fear and blight cards, and Time Passes prompts, show to the spirit that is asked.
    - A game-over screen for everyone.
11. **Absent and slow players.**
    - Show who is connected (SSE open) and who has not acted for a while.
    - What the table can do about an absent spirit: the 2-minute rule is built; decide whether the host can also skip or replace a seat.
    - A paused game: nobody connected for a long time, the host unloads it, the first player back reloads it.
12. **Tests over the API.**
    - Several `HttpClient`s play one game through the real endpoints (`SpiritIsland.Web.Tests`).
    - A random-play game over the API like `MultiplayerRandomPlay_Tests`, with two or three seats and random questions answered.
    - Stale version, rejected pick, dropped action, reconnect, restart in the middle of a step.
    - An SSE test: every commit is pushed to every seat once.
13. **Try it with real people.**
    - Two browser tabs on one machine, then two devices with `--lan`, then `--wan` (the access token is the only protection).
    - Write down what was confusing and fix it before anything is added.

## Also worth thinking about

- **Bot seats** (a seat that picks at random, or the first option) so one person can test a three-seat game alone.
- **Hidden information** needs its own tests; the solo `PlayerObservation` checklist covers the invader deck and fear cards, not other spirits.
- **Mobile layout**, already open in the solo plan, matters more with several panels.
- **Chat or quick messages** ("ready", "wait"); probably later.
- **Game-over and rematch**, the same table and a new seed.
- **Undo** is not offered: an action is final once submitted; say so in the UI.
- **Rule choices** at setup: scenarios, adversary per game, optional rules.
- **Limits**: games held in memory, games per server, old games removed from disk, rate limits on the endpoints.
- **Names and colours** for players, kept apart from spirit names.
- **Update the engine plan** if the web shows the engine needs something (for example a per-seat event feed instead of the game-wide events).

## Open questions

- What may a player see of another spirit (decision 5 above)?
- Can a player leave and another take the seat mid-game?
- Is the creator special (starts the game, can remove a player), or is the table equal?
- Are 5 and 6 spirits wanted (more board layouts, and the island gets large)?
