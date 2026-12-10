# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

A C# (.NET 10) implementation of the Spirit Island board game: a rules engine, expansion modules, and several front ends (WinForms, MAUI, an MCP agent server, and a web client). Rules: `docs/rules.md` (condensed from the PDF in `docs/`). `docs/history.md` is the project timeline.

## Commands

```
dotnet build SpiritIsland.sln
dotnet test SpiritIsland.Tests                                  # engine, cards, spirits, serialization
dotnet test SpiritIsland.Web.Tests                              # web server (HTTP-level, via WebApplicationFactory)
dotnet test SpiritIsland.Tests --filter "FullyQualifiedName~SomeTest"   # one test or class
```

xUnit + Shouldly. Test collections run serially (`parallelizeTestCollections: false`). Test helpers (`Given_InitSummary("2E@1")`, `Given_IsOn(space)`, `ConfigSpirits(...).BuildGame()`) are catalogued in `SpiritIsland.Tests/HowToTest.md`; `howto.md` (repo root) has engine recipes (time-passes cleanup, mods, pushing tokens) and how to run the MAUI Windows build (`pwsh SpiritIsland.Maui\run-windows.ps1`: it must run as a registered MSIX package, not the raw exe).

### Web server and client

- Run: `dotnet run --project SpiritIsland.Web` (http://localhost:5000). Add `-- --lan` to listen on the network (`--wan` also asks the router to forward the port). Games are saved as JSON under `<bin>/games` (`GamesDir` setting overrides).
- Building `SpiritIsland.Web` also builds the client (`BuildClient` target: `npm ci` if needed, then `npm run build` in `SpiritIsland.Web/client` into `wwwroot/`). `-p:SkipClientBuild=true` skips it. **A running server locks its `bin`**, so to build or test while one runs, send output elsewhere: `-o <dir>` (build) or `--artifacts-path <dir>` (test), with `SkipClientBuild`. The server and the build share `wwwroot`.
- Client (`SpiritIsland.Web/client`, Vite + Preact, TypeScript): `npm run dev` (Vite proxies `/api` to a server on 5080), `npm run typecheck`, `npm run build`. Browser scripts (puppeteer, need Chrome; set `CHROME`): `npm run smoke` is the main multiplayer end-to-end check (`SMOKE_SHOTS=<dir>` saves screenshots); `drag`, `tabs`, `narrow`, `notices`, `growth` etc. are in `client/scripts/`. A server must already be running on 5080 (`SMOKE_URL` to change).
- Types flow server → client: building the server writes `client/openapi.json` (committed); `npm run gen` turns it into `src/api/types.ts` (committed); `src/api/model.ts` has friendly aliases. After changing records in `SpiritIsland.Web/View/Views.cs`, build the server, then run `npm run gen`.
- Pictures: `scripts/copy-images.mjs` makes `public/img` (generated, not committed) from the repo's `artwork/` folders (shrunk to ≤128px except card art/terrain/spirits). A new artwork folder needs adding to `FOLDERS` there. Everything under `/img` and `/assets` is served with a one-year immutable cache, so replaced art needs a hard refresh.
- Design, decisions and what's open: `docs/WebClient-Plan.md`; what the desktop apps have that the web lacks: `docs/WebClient-Gaps.md`; multiplayer: `docs/web-multi-player`.

## Architecture

**Engine (`SpiritIsland/`)** is UI-free. Content is added by expansion modules that register through a `GameComponentProvider`: `SpiritIsland.Basegame`, `BranchAndClaw`, `JaggedEarth`, `FeatherAndFlame`, `NatureIncarnate`, `Horizons` (spirits, aspects, power cards, fear and blight cards, adversaries). `GameConfiguration` (spirits, boards, adversary, aspects, shuffle seed) builds a `GameState`; a `GameBuilder` (`SpiritIsland/Config/`, made from the modules' providers) looks spirits, aspects and adversaries up by name. Each front end lists the modules it offers (e.g. `SpiritIsland.Web/Oracle/GameSetup.cs`).

Things that need several files to see:
- **Everything the player decides is an async `Select` prompt** (`SpiritIsland/Select/`), raised from inside engine code running as `Task`s. A decision is only ever pending while that task is suspended.
- **`ActionScope` is `AsyncLocal`**: per-game/per-action state lives in the execution context, not statics. Games can run in parallel only in separate contexts (`Task.Run` per game with `ActionScope.Initialize` inside).
- **Saving = restoring a checkpoint and replaying the player's picks.** A suspended async action can't be serialized, so the in-progress action is never stored: the checkpoint JSON (`GameState.RestoreFromJson`, see its doc comment for save/restore rules for engine code) plus the list of picks is. Replay must be deterministic (seeded shuffle); **picks are identified by option text, not index**, because option order can differ after a restore. `SpiritIsland/Serialization/` and `Solo/` (`SoloGameFile`) hold this.
- Tokens, mods and per-space state live in `Tokens/` (`Space`, `HumanToken`, mods implementing `IEndWhenTimePasses` etc.); time-passes cleanup, invader phase and fear/blight are driven from `GameState`.

**Front ends**
- `SpiritIsland.WinForms` (desktop, the most complete UI) and `SpiritIsland.Maui` (phone/desktop; images are `MauiImage` items from `artwork/`) call the engine directly. `SpiritIsland.ArtGen` generates art (presence tokens).
- `SpiritIsland.Mcp`: MCP server for AI agents to play (`Agent/AgentGame.cs` is the replay/step pattern the web oracle copies; `PLAYING.md` is the guide for agents playing, `PlayerObservation` is the hidden-information-safe view).
- `SpiritIsland.SelfPlay`: console runner that plays many games headlessly through `AgentGame` with a policy (`--help`), one CSV row per game, scored by the official optional score (`SpiritIsland/Core/GameScore.cs`). Plan and log: `docs/self-play/`.
- `SpiritIsland.Web`: ASP.NET minimal API + the TypeScript client. The server **never holds an in-progress action**: `Oracle/OracleSession` loads the checkpoint, replays `{checkpointVersion, picks so far}`, and returns the next prompt and options; a completed action commits a new checkpoint (stale version → 409). `View/` projects `GameState` into player-visible records (`GameViewBuilder`, `StaticViewBuilder`, `Views.cs`) with no ASP.NET types, hiding what a player can't see (deck order, face-down fear/blight). Layout geometry is computed server-side and sent as plain coordinates. `Multi/` is the multiplayer table: lobby, seats, one `MultiGameHost` per game, `ChangeHub` pushing changes over server-sent events (`/api/lobbies/{id}/events`, `/api/tables/{id}/events`). Requests need the shared access token (`AccessToken.cs`, header `X-Access-Token`).
- The client's option targets are one record with a `kind` plus optional fields (not a class hierarchy), because that is what OpenAPI describes cleanly.

## Conventions and gotchas

- **Plans in progress are named `plan.md`**, one per topic folder under `docs/` (e.g. `docs/multi-spirit/plan.md`), often with a `log.md` beside it. The plan holds the present and future only; the log is the append-only past. (Older names such as `Current-Plan.md` were renamed to this; `docs/WebClient-Plan.md` predates the convention.)

- **Engine bug fixes get their own commits, apart from branch work**, so they can be cherry-picked to `main` without the branch. A fix commit holds only the fix and its test (engine, expansions, `SpiritIsland.Mcp`, `SpiritIsland.Tests`): no feature code, no branch docs, nothing that needs the branch to build. Note the fix in the branch's log in a separate commit.

- Source files are CRLF in the working tree (`core.autocrlf`); match neighbours and edit with the Edit tool. `sed -i` in Git Bash silently converts CRLF to LF.
- `.mcp.json` and `artwork-cleanup-plan.md` are intentionally untracked; don't commit them. `todo.txt`, `bugs.txt`, `totest.txt` are the author's own notes.
- Power card artwork in `artwork/powers/` is committed; keep the artist footer until the images are replaced.
