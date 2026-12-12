# Spirit Island

A C# (.NET 10) implementation of the board game Spirit Island: a rules engine, the base game and its expansions
(Branch & Claw, Jagged Earth, Feather & Flame, Nature Incarnate, Horizons), and several ways to play it: a web app
(solo and multiplayer), a Windows desktop app, a MAUI app, and an MCP server for AI agents.

The game rules, condensed, are in [docs/rules.md](docs/rules.md).

## Running the web app

### What you need

- The [.NET 10 SDK](https://dotnet.microsoft.com/download).
- [Node.js](https://nodejs.org/) (with npm), to build the browser client. The first build installs the client's packages
  (`npm ci`) by itself.

### Start it

From the repository root:

```
dotnet run --project SpiritIsland.Web
```

Then open http://localhost:5000. The page asks for the shared access token, which is set in
`SpiritIsland.Web/AccessToken.cs`.

Building the server also builds the client into `SpiritIsland.Web/wwwroot`. That step is skipped when the client and
artwork haven't changed; to skip it always (for example when only server code changed), add `-p:SkipClientBuild=true`:

```
dotnet run --project SpiritIsland.Web -p:SkipClientBuild=true
```

### Options

Options for the server go after `--`:

| Option | What it does |
|---|---|
| `--lan` | Other devices on your local network can connect (by default only this computer can). The server prints the addresses to open. |
| `--wan` | As `--lan`, and also asks your router (UPnP) to forward the port so the server can be reached from the internet. The only protection is the shared access token, so change it in `AccessToken.cs` first. |
| `--urls http://localhost:5080` | Listen on another port (5000 by default). |
| `--GamesDir <folder>` | Where saved games are kept (one JSON file each). By default `games` beside the server's binaries. Also settable as the `GamesDir` environment variable. |

For example, to play on phones and tablets on the same Wi-Fi:

```
dotnet run --project SpiritIsland.Web -- --lan
```

### Working on the client

To change the browser client with hot reload, run the server on port 5080, and the client's dev server beside it:

```
dotnet run --project SpiritIsland.Web --urls http://localhost:5080
```

```
cd SpiritIsland.Web/client
npm run dev
```

Then open the address Vite prints. It forwards `/api` to the server on 5080. `npm run typecheck` checks the client;
`npm run build` writes it into `wwwroot`. After changing the server's view records, build the server and run `npm run gen`
to regenerate the client's API types.

## Other ways to play

- **Windows desktop:** `SpiritIsland.WinForms` (the most complete UI). Run it from Visual Studio, or
  `dotnet run --project SpiritIsland.WinForms`.
- **MAUI (Windows, phones):** `SpiritIsland.Maui`. On Windows it has to run as a packaged app: `pwsh SpiritIsland.Maui\run-windows.ps1`
  (see [howto.md](howto.md)).
- **AI agents:** `SpiritIsland.Mcp` is an MCP server an agent can play through; [SpiritIsland.Mcp/PLAYING.md](SpiritIsland.Mcp/PLAYING.md)
  is the guide for agents.

## Building and testing

```
dotnet build SpiritIsland.sln
dotnet test SpiritIsland.Tests
dotnet test SpiritIsland.Web.Tests
```

A running web server locks its `bin` folder; to build or test while it runs, send the output elsewhere with
`--artifacts-path <folder>` (and `-p:SkipClientBuild=true`).

## More

- [howto.md](howto.md): recipes for working on the engine.
- [CLAUDE.md](CLAUDE.md): the architecture in more depth, and the project's conventions.
- [docs/history.md](docs/history.md): the project's timeline.
