# Thunderspeaker: how it works and what was tried

Code: `SpiritIsland.Basegame/Spirits/ThunderSpeaker/`. Written 2026-12-12. Parked at 1-4 wins of 25 (seeds 1-25,
`look:8:rules3:2` 3/25); nothing tried moved it past noise.

## The parts

**Special rules:**
- *Ally of the Dahan:* when a Dahan moves out of one of its lands, 1 presence may move with it. Its presence travels
  with its army.
- *Sworn to Victory:* after a Ravage destroys Dahan, destroy 1 of its presence within 1 for each. Losing Dahan costs
  presence; 3-5 of 25 games end "Thunderspeaker is Destroyed".

**Growth** (pick one): Reclaim All + 2 Power Cards; 2 presence onto Dahan lands (range 2 and 1); 1 presence + 4 Energy.

**Presence tracks:** Energy 1, air, 2, fire, sun, 3 (slow income). Card plays 1, 2, 2, 3, reclaim 1, 3, 4.

**Starting cards:**
- *Manifestation of Power and Glory* ($3, Slow, a land with its presence and Dahan): 1 fear; each Dahan deals damage
  equal to its presence there (3 Dahan, 2 presence: 6 damage). Its big hit.
- *Sudden Ambush* ($2, Fast, range 1): gather 1 Dahan; each Dahan destroys an Explorer.
- *Words of Warning* ($1, Fast, range 1 Dahan land): Defend 3, and its Dahan strike at the same time as the Invaders.
- *Voice of Thunder* ($0, Slow): push up to 4 Dahan, or 2 fear.

**Innates:** *Gather the Warriors* (gather 1 Dahan per air; push 1 per sun) and *Lead the Furious Assault* (destroy 1
Town per 2 Dahan; 1 City per 3 Dahan); both Fast with 4 air.

How it should play: stack Dahan with 2 presence (Ally of the Dahan carries presence along), keep them alive with Words
of Warning, and strike with Manifestation. That needs 3 energy a turn for Manifestation, so the Energy track or the
+4 Energy growth.

## What the search does

Seed 2 (look:8): after round 1 its income stays 1 a turn and it plays 1 card of 3. The evaluation (fitted to River)
pays 4.7 per card play and 1.4 per energy of income, and nothing for energy saved, so presence comes off the card-play
track and growth gains cards (Majors it can't pay for, forgetting its own cards to take them). Manifestation, played
once in round 1 (on a land with no Invaders), is never played again.

## Tried (look:8, seeds 1-25 unless noted)

| Change | Wins |
|---|---|
| default `look:8:rules3:2` | 3 (1 in the all-spirit run) |
| look:16 | 1 |
| continuations without `major`; with `minor`; with `minor` + `energy` | 3, 2, 2 |
| continuations from the Energy track (`etrack`), and also `cards=0` | 2, 1 |
| continuations `afford`, `cards=0` | 4 |
| `dahan=2`; `dahan=2,presence=2,destroyed=2` | 4, 1 |
| new feature `bank` (Energy saved) 0.7, 1.5 | 3, 1 |
| new feature `armed` (Dahan in its lands) 1; with bank 0.7 | 2, 1 |
| `afford` + `energy=4.7,plays=1.4` (income now rises; plays fall to 1 of 1) | 1 |
| `afford` + `energy=4,plays=3`; `energy=6,plays=2,bank=0.7` | 3, 3 |

Reweighting changes how it plays (income rises) but not how often it wins: the problem is not one weight. Next ideas:
a continuation rule that plays Manifestation where Dahan, presence and Invaders meet, and gathers Dahan there first;
an expert's notes on a loss: seed 2 is written out for that in `../reviews/thunderspeaker-seed2.md`.
