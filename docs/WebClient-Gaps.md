# Web client: what the desktop apps have that it lacks

Compared with the WinForms app (`SpiritIsland.WinForms`) and the MAUI app (`SpiritIsland.Maui`), as of December 2026. Each item says which app has it and how hard it would be to add.

**Difficulty**
- **Easy:** client only, or the data is already sent. Hours.
- **Medium:** a new field in the view or the API as well as the client, or a new component. About a day.
- **Hard:** needs engine work or a new layout. Several days.

`WebClient-Plan.md` ("Still open") has the web's own open work; items that are also there are marked "(in the plan)".

## Helpful: easier or faster to play

| # | Missing | Has it | Difficulty | Notes |
|---|---|---|---|---|
| 8 | **Arrows for push and gather.** WinForms draws the arrows from the engine's `IHaveArrows` decisions, for example where a push will go. The web draws arrows only for moves. | WinForms | Medium | Add the arrows (from, to and token) to `DecisionView`. `moves.ts` and `Island.tsx` already draw arrows. (the plan says these are not drawn) |
| 9 | **Seeing a pile as whole cards.** WinForms draws the hand, played cards and discard as full card pictures. MAUI shows card pictures in its cards overlay. The web shows one line per card, with the full card in a popover. | Both | Medium | `PowerCardFace` already draws the full card. Add a "show as cards" view for a pile. (in the plan, under "Ideas to look at again later") |
| 10 | **Playing several cards at once, with a preview.** In MAUI's card overlay you move several cards to Played, see the energy left, the total elements, and which innate tiers those elements reach, then press Accept. The web plays one card per pick. | MAUI | Medium-Hard | The engine asks for one card at a time. The client could stage cards and send the picks in order, but undoing and validating a partial set needs care. The innate-tier status the web already shows covers part of this. |
| 12 | **The Forgotten pile.** MAUI shows the forgotten cards. The web shows a Forget area only while a card is being forgotten. | MAUI | Easy-Medium | Needs the spirit's forgotten cards in the view. |
| 13 | **Fitting the island to the screen automatically.** MAUI turns the island to whichever of several angles makes it smallest (`PointMapper.FitPointsInViewportHeight`). The web turns only with its rotate buttons. | MAUI | Easy-Medium | Pick the best angle from the land corners when a game opens, then let the buttons take over. (in the plan, as "Island rotation") |

## Nice to have, or for developers

| # | Missing | Has it | Difficulty | Notes |
|---|---|---|---|---|
| 15 | **A phone layout.** MAUI is built for a phone in portrait: a compact invader and spirit summary, a small island, the decision, and the cards and spirit panel as overlays. The web needs about 1400 x 900. | MAUI | Hard | A second layout, not a tweak. (in the plan, as "Mobile layout") |
| 16 | **The full log.** WinForms shows every entry, including debug lines (indented), and has a word-wrap switch. MAUI colours entries by type (invaders blue, losses red, phases lavender, and so on). The web log shows only the filtered lines, with a style for each kind. | Both | Easy-Medium | A "details" switch would need the server to send debug lines too. Colours are CSS on the existing `log-{kind}` classes. |
| 17 | **Debug views.** WinForms' View menu draws the layout regions and each land's token slots ("Toggle Debug UI"), and can list every token in every land ("Space"). | WinForms | Easy-Medium | Developer-only, and could sit behind a query-string flag. |
| 18 | **Cheat: add a card to the hand.** WinForms' Mod > Add Card. | WinForms | Medium | The oracle replays picks, so any change has to be saved in the game record and replayed, or it is lost on the next request. |
| 19 | **A keyboard shortcut for Done.** WinForms gives the Done button Alt+D. The web's only shortcut is Escape (put back what was picked up). | WinForms | Easy | Also worth considering: number keys for the options in the decision panel. |

## Done

Added in December 2026 (numbers as first listed):
- **1. England's High Immigration slot.** The view sends every active invader slot (`InvadersView.Slots`).
- **2. Adversary rules during a game.** The adversary's flag in the status bar opens them.
- **3. Adversary levels when starting a game.** Each level's title is in the Level list, and the rules up to the chosen level (loss condition, difficulty, fear cards) show under it, solo and at a table (`SetupOptions.AdversaryInfo`).
- **4. The blight card at any time.** A small blight card in the status bar (healthy side or flipped) opens big.
- **5. Aspects in a solo game.** `NewGameRequest.Aspects`, checked against the spirit's aspects and their clashes; kept for "Replay game".
- **6. Invader discard pile and the next card's stage.** The discard pile is left of the invader slots in the status bar, the next card's stage on the deck at their right.
- **7. A status bar of pictures.** Pieces, card backs, the terror icon, the flag, and invader cards drawn as InvaderCardBuilder draws them.
- **11. A picture grid for picking a spirit.** `SpiritPicker.tsx`, solo and at a table, with recent spirits first.
- **14. The Command the Beasts card.** Its notice shows the card, as CmdBeastBuilder draws it.
- **Growth action pictures.** Not on the first list. Each growth action shows its artwork/growth picture, named from its text as MAUI does (`SpiritPanel.tsx`); the text shows for the three actions with no artwork yet (`EveryGrowthAction_HasAPicture` lists them).

## Already matched or deliberately different

These are not gaps:
- New game, replay with the same seed, saved games, and spirits played recently.
- Undo, and Rewind in solo games (back to the start of the previous action; the server keeps the last 20 checkpoints).
- The log dialog.
- Element and deck choice.
- Fear and blight card pop-ups.
- Sacred sites, strife, and damage shown on tokens.
- The game-over banner.
- Resuming after closing.

Deliberately different:
- **Picking with a confirm step (MAUI).** You pick an option, then press Accept. The web picks at once and relies on Undo.
- **Panels that grow when they have options (WinForms).** The web keeps one layout and uses pan, zoom and a resizable side panel.
- **Custom presence colour (WinForms).** The new-game dialog has this check box, but it is not wired to anything.
