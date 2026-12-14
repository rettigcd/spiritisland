# Vital Strength of the Earth, board C seed 300: a human win

Played by the author in the web client (solo, board C, no adversary, Command the Beasts on). **Victory, Terror Level 2
(no Towns or Cities), round 7.** Reconstructed from the web save's log and snapshots with the author
(`VitalStrength_win_log_reconstructed.txt`; rounds 1-4 from memory, 5-7 from snapshots). For comparison,
`look:32:rules3:2` on the same board and seed (Command the Beasts off) lost to Blighted Island in round 11.

## Round by round

| Round | Growth | Presence placed | Cards | What happened |
|---|---|---|---|---|
| 1 | G3 (+2 Energy, presence range 1) | energy 3 -> C6 | Draw of the Fruitful Earth -> C5 | 2 Explorers and a Dahan gathered into C5 |
| 2 | G2 (gain card, range 0): Minor, Hazards | card play -> C6 (sacred site) | A Year of Perfect Stillness -> C2 | C2 skips the Ravage; C6 Ravage: Defend 3, the Dahan kill the Town |
| 3 | G3 | energy 4 -> C8 | Hazards -> C7 (a Beast) | |
| 4 | G2: **Major, Vanish Softly Away** (forgets Stillness) | card play -> C8 (sacred site) | Guard -> C5 (Blight off, Defend 4); **Vanish -> C2** | C5 Ravage: Dahan kill a Town and 3 Explorers; Vanish removes the City and Town just built on C2 |
| 5 | G1 (Reclaim All) | card play -> C5 | Hazards -> C2; **Vanish -> C8** | Command Beasts: fear, a kill, a push; C6 Dahan kill a Town; Vanish removes the City and Town just built on C8 |
| 6 | G2: **Major, Forests of Living Obsidian** (forgets Hazards) | card play 3 -> C5 (sacred site) | Obsidian -> C7; Draw -> C2, **repeated** by Gift of Strength; **Rituals of Destruction -> C2** | C5: Defend 5, Dahan kill a Town and an Explorer; Obsidian kills C7's Town; Draw twice gathers 4 Explorers and 3 Dahan into C2, then Rituals (3 Dahan) clears it |
| 7 | G1 (Reclaim All) | energy 6 -> C4 (sacred site) | Guard -> C2; Vanish (never resolved) | Depopulation removes the last Town: win before Slow |

## What won it

1. **A Major that undoes a Build, on a two-round cycle.** Vanish Softly Away ($3, Slow, range 2: remove 1 Invader and
   1 Explorer/Town) was played the turn it was gained and again the next turn, each time on the land that had just
   built a City (C2, then C8). Being Slow, it lands after the Build, so it removes the City and Town that the Build
   made. Reclaim All every other round (5, 7) kept it in hand.
2. **Energy first, then cards.** Growth alternated G3 (+2 Energy, presence on the energy track) and G2 (a card and
   presence on the card-play track, range 0 onto the land placed the round before). The energy track reached 4 a turn
   by round 3, so the Majors (Vanish $3, Obsidian $4, Rituals $3) were payable as soon as they were drawn. Only one
   Minor was taken (Hazards), and it was forgotten once something better came.
3. **Dahan brought to the killing.** Draw of the Fruitful Earth gathered Dahan with the Explorers (rounds 1 and 6).
   In round 6 the free repeat from Gift of Strength went on Draw ($1), not on a costly card, to get the third Dahan
   into C2 so that Rituals of Destruction did its +3 damage. Dahan in sacred sites (Defend 3, or 4-5 with Guard or a fear
   card) killed a Town in C6 (rounds 2 and 5) and in C5 (rounds 4 and 6) without taking damage.
4. **Stillness spent early and then forgotten.** A Year of Perfect Stillness stopped C2's Ravage in round 2, then was
   the card forgotten for the first Major.
5. **The end was by Terror Level 2**, clearing Towns and Cities, in round 7. Fast for this spirit: the seed 100 win
   took 10 rounds and nearly ran out of Invader cards.

## Against the policy (same board and seed, look:32)

- **Minors, not Majors.** G2 in rounds 1-3, each drawing a Minor (Animated Wrackroot, Uncanny Melting, Visions of
  Fiery Doom). The first Major came from the Blight card in round 6, the first one drawn by growth in round 7, and that
  one (Vengeance of the Dead) was forgotten at once. The profile says "major", but the major/minor choice is searched,
  and two Invader phases ahead a $0-1 Minor looks better than a $3-4 Major.
- **Card plays before energy.** Card-play track in rounds 1-2, energy only in rounds 3-4: four cheap cards and $2-3 a
  turn, against the author's two Majors on $4 a turn.
- **Vanish used late and differently.** Taken from the Blight card in round 6, it was aimed at a damaged Town (C4, "remove
  all damaged") and at a lone Town and Explorer (C7), not at the land that had just built a City.
- **What it did the same:** Draw of the Fruitful Earth into the Rituals target (round 5, C5), and growth on the cycle
  rule's two-round pattern (new land, then G2 there).
- The blight cascade came in round 6 (the Blight card flipped) and the game was lost to blight in round 11.

## What to try

- Let the rules make the major/minor choice for Vital Strength (always major, or majorif: major when Energy plus
  income reaches 4), so the search can't trade the Major for a cheap Minor. **Tried, worse:** seeds 101-130,
  always major 11/30, majorif 13/30, against 16 for the current setting. Taking Majors alone doesn't do it: the plan
  is the Major *and* its use (Vanish on the land just built, Draw to bring the Dahan for Rituals).
- Aim Vanish Softly Away, when played Slow, at the land the Build card just hit with the most Town/City health: the
  "undo the Build" use.
- Energy-track placements first while the hand holds a card costing more than income (a softer `afford`).
