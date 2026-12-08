# Replacement artwork (in progress)

New art goes here until it is ready to replace `artwork/`. Nothing builds from this folder,
so the apps keep using `artwork/` until we switch over.

Use the same subfolders and file names as `artwork/`:

| Art | File |
|---|---|
| Power card picture | `powers/{Card Title}.png`, e.g. `powers/The Jungle Hungers.png` |
| Spirit art | `spirits/spirit_{spirit name in snake_case}.jpg`, e.g. `spirits/spirit_river_surges_in_sunlight.jpg` |

Preview with the new art (files here are used instead of the same-named files in `artwork/`):

```
dotnet run --project SpiritIsland.ArtGen -- cards --new-art "The Jungle Hungers" "Purifying Flame"
dotnet run --project SpiritIsland.ArtGen -- presence --new-art
```

- `cards` saves whole cards into `artwork-preview/new/`; compare with `artwork-preview/` (old art).
- `presence` draws presence tokens from the new spirit art into `presence_tokens/` here.

Switching over: copy each folder's files into the same folder under `artwork/`.
