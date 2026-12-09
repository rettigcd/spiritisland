# Web client: what the desktop apps have that it lacks

Compared with the WinForms app (`SpiritIsland.WinForms`) and the MAUI app (`SpiritIsland.Maui`), as of December 2026. Each item says which app has it and how hard it would be to add.

**Difficulty**
- **Easy:** client only, or the data is already sent. Hours.
- **Medium:** a new field in the view or the API as well as the client, or a new component. About a day.
- **Hard:** needs engine work or a new layout. Several days.

`WebClient-Plan.md` ("Still open") has the web's own open work; items that are also there are marked "(in the plan)".

## Needed: the player can't see something the rules depend on

| # | Missing | Has it | Difficulty | Notes |
|---|---|---|---|---|
| 1 | **England's extra Build slot (High Immigration).** England puts a second Build slot before Ravage. The status bar shows only Build and Ravage, so those cards don't appear. | Both | Easy-Medium | `InvadersView` is built from `deck.Build` and `deck.Ravage`. Send `deck.ActiveSlots` instead, each with its name and cards, and draw one slot for each (MAUI's `HasHighBuild`, WinForms' `InvaderCardRect`). |
| 2 | **Adversary rules during a game.** In both apps, clicking the adversary's flag shows `IAdversary.Describe()`. | Both | Easy | The text is already sent as `SetupView.Adversary.Rules` but nothing shows it. Add a menu item or a status-bar button that opens a dialog. (in the plan, as "Game info") |
| 3 | **What each adversary level does, when starting a game.** WinForms shows the selected level's description. MAUI lists every level with its title and description, plus the adversary's loss condition. | Both | Easy-Medium | `SetupOptions.Adversaries` sends only level numbers. Send each level's title and description and the loss condition, and show them under the Level picker. The same applies to the multiplayer lobby. |
| 4 | **The blight card after its pop-up closes.** WinForms always shows the blight card (healthy or blighted) in its status bar. The web shows the card's name as text, and its effect only in the one-time pop-up. | WinForms | Easy | Make "Blight on card" open the `BlightCard` from `bigCards.tsx`. `BlightView` needs the `BlightCardView` fields as well. |
| 5 | **Aspects in a solo game.** MAUI's new-game page offers the chosen spirit's aspects. The web lobby has them for multiplayer seats but not for solo. | MAUI | Easy | `/options` already lists aspects and conflicts. Add `Aspects` to `NewGameRequest` and `GameSetup`, then reuse the lobby's aspect picker. |

## Helpful: easier or faster to play

| # | Missing | Has it | Difficulty | Notes |
|---|---|---|---|---|
| 6 | **Invader discard pile and the next card's stage.** WinForms shows the discard pile, turned sideways, with a count. MAUI shows the stage (I/II/III) of the next invader card on the deck. | Both | Easy | `InvadersView.Discards` is already sent but not shown. The stage needs one new field. |
| 7 | **A status bar of pictures, not words.** Both apps draw the phase icon, the invader cards, the fear pool and fear deck as pieces and cards, the terror-level icon, the blight pieces and the adversary flag. The web status bar is text, apart from the invader card codes. | Both | Medium | The artwork is already in `public/img` (`card_fear_back`, `piece_fear`, `piece_blight`, terror icons, flags). Mostly CSS and layout, but it must fit the bar's height. |
| 8 | **Arrows for push and gather.** WinForms draws the arrows from the engine's `IHaveArrows` decisions, for example where a push will go. The web draws arrows only for moves. | WinForms | Medium | Add the arrows (from, to and token) to `DecisionView`. `moves.ts` and `Island.tsx` already draw arrows. (the plan says these are not drawn) |
| 9 | **Seeing a pile as whole cards.** WinForms draws the hand, played cards and discard as full card pictures. MAUI shows card pictures in its cards overlay. The web shows one line per card, with the full card in a popover. | Both | Medium | `PowerCardFace` already draws the full card. Add a "show as cards" view for a pile. (in the plan, under "Ideas to look at again later") |
| 10 | **Playing several cards at once, with a preview.** In MAUI's card overlay you move several cards to Played, see the energy left, the total elements, and which innate tiers those elements reach, then press Accept. The web plays one card per pick. | MAUI | Medium-Hard | The engine asks for one card at a time. The client could stage cards and send the picks in order, but undoing and validating a partial set needs care. The innate-tier status the web already shows covers part of this. |
| 11 | **A picture grid for picking a spirit.** MAUI shows a grid of spirit badges with recent spirits first. WinForms has a tile view of spirit pictures. The web has a drop-down, followed by a preview of the chosen spirit. | Both | Easy | The badges are already served (`spiritImageUrl`). |
| 12 | **The Forgotten pile.** MAUI shows the forgotten cards. The web shows a Forget area only while a card is being forgotten. | MAUI | Easy-Medium | Needs the spirit's forgotten cards in the view. |
| 13 | **Fitting the island to the screen automatically.** MAUI turns the island to whichever of several angles makes it smallest (`PointMapper.FitPointsInViewportHeight`). The web turns only with its rotate buttons. | MAUI | Easy-Medium | Pick the best angle from the land corners when a game opens, then let the buttons take over. (in the plan, as "Island rotation") |
| 14 | **The Command the Beasts card.** WinForms shows the reminder card's picture in the status bar, and MAUI pops up its text. The web shows it as a text notice. | Both | Easy | Show it as a card in the notice, like the fear and blight cards, if the artwork exists. |

## Nice to have, or for developers

| # | Missing | Has it | Difficulty | Notes |
|---|---|---|---|---|
| 15 | **A phone layout.** MAUI is built for a phone in portrait: a compact invader and spirit summary, a small island, the decision, and the cards and spirit panel as overlays. The web needs about 1400 x 900. | MAUI | Hard | A second layout, not a tweak. (in the plan, as "Mobile layout") |
| 16 | **The full log.** WinForms shows every entry, including debug lines (indented), and has a word-wrap switch. MAUI colours entries by type (invaders blue, losses red, phases lavender, and so on). The web log shows only the filtered lines, with a style for each kind. | Both | Easy-Medium | A "details" switch would need the server to send debug lines too. Colours are CSS on the existing `log-{kind}` classes. |
| 17 | **Debug views.** WinForms' View menu draws the layout regions and each land's token slots ("Toggle Debug UI"), and can list every token in every land ("Space"). | WinForms | Easy-Medium | Developer-only, and could sit behind a query-string flag. |
| 18 | **Cheat: add a card to the hand.** WinForms' Mod > Add Card. | WinForms | Medium | The oracle replays picks, so any change has to be saved in the game record and replayed, or it is lost on the next request. |
| 19 | **A keyboard shortcut for Done.** WinForms gives the Done button Alt+D. The web's only shortcut is Escape (put back what was picked up). | WinForms | Easy | Also worth considering: number keys for the options in the decision panel. |

## Already matched or deliberately different

These are not gaps:
- New game, replay with the same seed, saved games, and spirits played recently.
- Undo.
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
