# Game reviews for expert annotation

Each file is one self-play loss, written out decision by decision so a human player can say where it went wrong. They come from `--replay` of the best setting we have for the spirit (see the spirit's page under `../spirits/`).

## Reading the board tables

A table is printed at the start of each round. Each cell lists counts and token letters; `@n` is the piece's remaining health.

| Letter | Piece |
|---|---|
| E | Explorer |
| T | Town |
| C | City |
| D | Dahan |
| B | Blight |
| Z | Disease |
| A | Beast (Animal) |
| G | Defend (Guard) |
| W | Wilds |
| M | Badlands |
| I | Isolate |
| VSotE etc. | The spirit's presence (initials of the spirit's name) |

Indented italic lines such as _Building:W_ / _Exploring:J_ show the invader card for that step (the terrain letter: J jungle, W wetland, M mountain, S sands).

## How to annotate

Add a line under any decision you disagree with, starting with `>>`:

```
- **[12]** Select Growth (6 options) → **Gain Power Card ...**
  >> should have reclaimed: hand had only 1 playable card
```

What helps most, in order:
1. The decision number and the choice you would have made.
2. A short reason ("A5 builds next turn", "save energy for X").
3. A general rule if one applies ("always add presence before round 3").

Rules that apply in many games are the most useful: they become new rules or features for the search, and are checked on 100+ games.
