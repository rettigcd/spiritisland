# Vital Strength of the Earth, seed 100: a human win

Played by the user in the web client on 2026-12-12 (game `3ec064b6`: board A, solo, no adversary, Command the Beasts on).
Result: **Victory, Terror Level 2 (no Towns or Cities), round 10**, with one Invader card left in the deck: one more round
or two and time would have run out. For comparison, `look:8:rules3:2` on seed 100 (Command the Beasts off) lost to
Blighted Island in round 6.

The web save keeps the final state and a log of presence placed, pieces moved, Invader actions and fear cards. It does
not keep growth choices or card plays: those below are inferred (Defend totals, "build stopped by", gathers and pushes)
and marked *inferred*.

## Round by round

| Round | Presence placed | Powers (from the log) | Invaders |
|---|---|---|---|
| 1 | energy track → A1 | Stillness on A4 (*inferred*: build stopped) | Town built A7 |
| 2 | card-play track → A4 | Draw of the Fruitful Earth into A4: 2 Explorers, 1 Dahan | A4 Ravage: 1 damage, lone presence survives; A7: 1 Dahan dies, Blight |
| 3 | **G2**: gain a Minor (Elusive Ambushes); card-play track → A8 (a sacred site) | Defend 4 on A3 and 7 on A8 (*inferred*: Guard the Healing Land twice, the second by Gift of Strength) | A3: 2 Dahan kill a Town; A8: City + Town + Explorer do nothing |
| 4 | **G2**: gain the Major, Strangling Firevine (forgetting Elusive Ambushes); energy track → A4 (a sacred site) | none seen | A2 Ravage undefended (City + Explorer, 4 damage) |
| 5 | energy track → A7 | Defend 4 on A1 (*inferred*: Guard) | A1 held; A6 (sacred site): Dahan kill an Explorer |
| 6 | **G2** (*inferred*): gain Nature's Resilience; card-play track → A7 (a sacred site) | Defend 9 on A8 (3 + Nature's Resilience 6); Stillness on A2 | First fear card (Tread Carefully). A8 holds again against City + 2 Towns + 2 Explorers |
| 7 | card-play track → A2 | Guard on A2 (Defend 4); Draw into A4: 2 Explorers, 2 Dahan | A2 held |
| 8 | **G2** (*inferred*): gain Call to Isolation; card-play track → A2 (a sacred site) | Call to Isolation pushes 2 Dahan (A7→A8, A4→A5); Stillness on A8 | Ravage 2W: no Invaders in any Wetland. A8's City and Towns have gone |
| 9 | energy track → A3 | Call to Isolation pushes Dahan A4→A3; Stillness on A8; Draw into A8: 2 Explorers, 2 Dahan | Depopulation (fear, Terror Level 2) removes a Town; A3: Dahan kill an Explorer |
| 10 | G1, Reclaim All (from the save); energy track → A3 (a sacred site) | Call to Isolation, repeated by Gift of Strength (a $0 card): Dahan to A6 and A1 | Dahan Raid (fear); Ravages in A1, A6 and A8: the Dahan kill the last Town and both Explorers. **Victory** |

## Final state

- Presence: both tracks emptied (8 energy, 4 card plays a turn). **Six sacred sites**: A2, A3, A4, A6, A7, A8, each with
  Defend 3. Every land with Dahan is a sacred site except A1.
- Hand 7 cards: the four starting cards, three Minors (Call to Isolation, Nature's Resilience, and Elusive Ambushes,
  forgotten to make room) and **one Major, Strangling Firevine** ($4, Slow: destroy all Explorers, add Wilds, damage per
  Wilds). The Major discard pile shows a single Major draw (3 cards turned down). A4 ends with 3 Wilds, so Firevine was
  likely played at least twice from A4 (Sands).
- Blight: 2 on the island (A4, A7); the Blight card never flipped (2 left on it).
- Fear: 3 cards in 10 rounds (Tread Carefully, Depopulation, Dahan Raid). The win was Terror Level 2 with 6 Explorers
  still on the board, which TL2 allows.

From the player afterwards: the Major came from the second G2 (round 4). The first G2 drew a Minor, which was then
forgotten to take the Major. Gift of Strength never repeated Firevine: there was only energy enough for a Minor. What
removed A8's City and Towns (rounds 6-8) isn't remembered. The other two Minors match the two later range-0 placements
(rounds 6 and 8), each played the turn it was gained.

## What won it

1. **Sacred sites everywhere the Invaders go, two rounds per land.** From round 2 the growth alternates: one round a
   presence into a new land (A4, A7, A2, A3), the next round G2 puts a second presence there (range 0) and gains a card.
   Every two rounds, one more land with Defend 3 and one more card. Six of eight lands ended with Defend 3. A Ravage there does nothing, and any Dahan there strike back.
   A8 took four Ravages by a City and Towns without losing anything.
2. **Dahan moved into the defended lands to do the killing.** Draw of the Fruitful Earth (three times) and Call to
   Isolation (pushing Dahan, rounds 8-10) put Dahan where the next Ravage would be. Dahan counterattacks in sacred-site
   lands killed a Town in A3 (round 3) and the last Town in A6 (round 10), and Explorers throughout. The big stack in A8
   (a City, 2 Towns) and the Town in A1 disappeared between Ravages, so cards removed them: Rituals of Destruction
   and Strangling Firevine are the likely ones, but the log doesn't show it.
3. **Stillness on the dangerous Build** (A4, A2, A8 twice): the land that would have grown into a City.
4. **Few cards, played often.** Seven cards and four plays a turn by the end. One Major (Firevine, round 4), never
   repeated. Gift of Strength repeated only cheap cards (Guard in round 3 if the inference holds, Call to Isolation in
   round 10). The win didn't come from repeating Majors: it came from the board.
5. **The end was a race against the Invader deck**, won at Terror Level 2 by clearing the last Town.

## Against the policy

The policy's losses (seeds 1-7 reviews, [../spirits/vital-strength.md](../spirits/vital-strength.md)) do the opposite on
most of these points: a lone presence into a land about to Ravage, Guard on lands that are already sacred sites,
Draw of the Fruitful Earth used to gather Explorers rather than Dahan, and sacred sites that never get Dahan to do
the killing. The human game turns presence into Defend 3 across the board first and only then into damage. Two
Invader phases of search can't see that pay off.
