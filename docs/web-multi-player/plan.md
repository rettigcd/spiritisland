# Plan: multiplayer on the web

The engine (`MultiplayerGame`, see `docs/multi-player/plan.md`) is on `main`, and the web server and client (`SpiritIsland.Web`, see `docs/WebClient-Plan.md` for the solo client they extend) can make a table, join it, play it and see it update. What has been built, and the decisions behind it, are in `docs/web-multi-player/log.md`. This file holds only what is left: delete finished items, and delete the file when it is empty.

## Steps

Each step ends with tests passing and is committed on its own.

1. **Try it with real people.**
    - Two browser tabs on one machine, then two devices with `--lan`, then `--wan` (the access token is the only protection).
    - Write down what was confusing and fix it before anything is added.

## Also worth thinking about

- **Spectators**: a read-only view of a table with no hidden information, by its own link.
- **Show on the board what other spirits changed** after a rejected action (today the other spirits' log lines are shown).
- **Free pan and zoom** of the island, and **rotating the island** so the player's board is nearest.
- **Bot seats** (a seat that picks at random, or the first option) so one person can test a three-seat game alone.
- **Hidden information** needs its own tests; the solo `PlayerObservation` checklist covers the invader deck and fear cards, not other spirits.
- **Mobile layout**, already open in the solo plan, matters more with several panels.
- **Chat or quick messages** ("ready", "wait"); probably later.
- **Rematch**: the same table and a new seed.
- **Undo** is not offered: an action is final once submitted; say so in the UI.
- **Rule choices** at setup: scenarios, adversary per game, optional rules.
- **Limits**: games per server, old games removed from disk, rate limits on the endpoints.
- **Names and colours** for players, kept apart from spirit names.
- **Update the engine plan** if the web shows the engine needs something (for example a per-seat event feed instead of the game-wide events).

## Open questions

- What may a player see of another spirit? (Today: what is on the table, not hands or discard piles.)
- Is the creator special (starts the game, can remove a player), or is the table equal?
- Are 5 and 6 spirits wanted (more board layouts, and the island gets large)?
