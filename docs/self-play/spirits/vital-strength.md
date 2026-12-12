# Vital Strength of the Earth: how it works and how to play it

A study of the spirit's parts (code in `SpiritIsland.Basegame/Spirits/VitalStrength/`), what each is for, and what the
self-play policy does with them. Written 2026-12-11, when `look:8:rules3:2` won 8 of 100 (seeds 1-100) with it.

## The parts

**Special rule, Earth's Vitality: Defend 3 in every land where it has a sacred site** (2+ presence). This is the spirit.
A Ravage by 1 Town + 1 Explorer (3 damage) does nothing to a defended land: no Blight, no Dahan lost, and the Dahan there
strike back for 2 damage each. Lands with a sacred site and Dahan are where Invaders die, and destroyed Towns and Cities are
where its fear comes from. It starts with one: 2 presence on its highest Mountain, 1 on its highest Jungle.

**Growth** (pick one):
- Reclaim All + presence at range 2: spreading out, a new land.
- Gain a Power Card + presence at **range 0**: on a land it already has presence in, so it makes or deepens a sacred
  site. The only growth that builds Defend 3 where it already stands.
- Gain 2 Energy + presence at range 1.

**Presence tracks:**
- Energy: 2, 3, 4, 6, 7, 8. Income 2 to start, and three of its four cards cost 3: it can't play a $3 card every turn.
- Card plays: 1, **1**, 2, 2, 3, 4. The first presence off this track gains nothing (still 1 play); the second gives 2.
  Energy first pays at once (+1 a turn, enough for a $3 card each turn); a second card play is only useful once there is
  energy to pay for two cards (5-6 a turn).

**Starting cards:**
- *Guard the Healing Land* ($3, Fast, range 1 from a sacred site): remove 1 Blight, Defend 4. For a land about to Ravage
  that has no Defend of its own (a sacred site's land already has 3), or to take Blight back.
- *A Year of Perfect Stillness* ($3, Fast, range 1): Invaders skip every action in the land this turn: Ravage, Build and
  Explore. For the land whose Ravage would hurt most and can't be defended (Towns and Cities, no Dahan).
- *Rituals of Destruction* ($3, Slow, range 1 from a sacred site, land with Dahan): 2 damage; **with 3+ Dahan, 5 damage and
  2 fear**. Its whole value is the 3-Dahan condition: 5 damage clears a Town and a City's worth of land, and 2 fear.
- *Draw of the Fruitful Earth* ($1, Slow, range 1): gather up to 2 Explorers and 2 Dahan. The setup card: Dahan into a
  sacred-site land make it a killing ground (they survive the Ravage and strike back) and reach Rituals' 3 Dahan; Explorers
  into it die there.

**Innate, Gift of Strength** (Fast, targets a spirit, itself solo): repeat a power card this turn costing up to 1
(1 sun 2 earth 2 plant), up to 3 (2 sun 3 earth 2 plant) or up to 6 (2 sun 4 earth 3 plant). The middle tier needs three
of its starting cards in play (Guard + Stillness + Rituals) and then repeats a $3 card: a second Rituals or Guard for free.

## How it should play

1. **Stop every early Ravage.** Solo, the Blight card holds only 3 Blight: three undefended Ravages flip it (seed 1: by
   round 4). Each Ravage land needs a sacred site, Guard, Stillness, or enough Dahan to win the fight.
2. **Sacred sites where the Invaders will come, with Dahan.** Growth's range-0 presence turns a 1-presence land into
   Defend 3; presence alone in a land about to Ravage, with no Defend, is just destroyed (seed 1, round 2: A1).
3. **Energy before card plays**, then card plays when two cards a turn are affordable.
4. **Draw, then Rituals:** gather Dahan into a sacred-site land to reach 3, then Rituals there (5 damage, 2 fear); both are
   Slow, so Draw resolves first in the same turn, or sets up the next.
5. **Guard and Stillness where there is no Defend yet**, never on a land a sacred site already covers.
6. Elements toward Gift of Strength's middle tier once three cards are played a turn.

## What the policy did (seed 1, look:8:rules3:2, lost round 6 to Blight)

- Round 1: presence from the card-play track (the slot that gains nothing).
- Round 2: a lone presence into A1, about to Ravage, no Defend: destroyed.
- Round 3: Guard on A8, a sacred site (Defend 3 against 3 damage, nothing to stop); the land that Ravaged and took Blight
  (A3) was out of range of every sacred site.
- Rituals twice on A6, with 1 Dahan (2 damage, no fear); Draw of the Fruitful Earth gathered an Explorer, never Dahan to
  set up Rituals. The Draw-then-Rituals combination never happened.
- The Blight card flipped in round 4.

Over 100 games: 8 wins; 66 Blighted Island (47 at Terror Level 1, about 2 fear cards), 26 time ran out (round 11). It
lasts, but never builds the Dahan stacks that make its damage and fear.

Why the search can't find it: the continuations are played by `rules3`, which aims every power at the land with most
Invaders. In them Rituals never meets 3 Dahan, so gathering Dahan shows no gain within two Invader phases, and the
search, which only compares continuations, has no way to see it. The fix belongs in the continuation policy: it has to
play the spirit's cards the way they are meant to be played.

## A second game (seed 2, the new extras and sitesAll=3,guarded=1,fearCard=5,fear=2,unreached=1; time ran out)

- Energy piled up unspent: 12-15 energy in rounds 6-9 with 4 card plays and only 6 cards owned (one card gained by
  growth, round 1; the rest was presence and reclaim). The spirit was short of cards, not of energy: Majors (4-7 energy)
  were affordable every turn and never taken.
- Defended lands without Dahan (A1, A8, each a sacred site) never lost a Ravage but never lost their Invaders either:
  Towns and Cities sat there all game and built. Defend only holds; the damage has to come from Dahan, Rituals and new
  power cards.
- Rituals never found 3 Dahan in range; Draw of the Fruitful Earth went to A5 and A6 (stacking 3 Dahan in A5 once).
- Gift of Strength reached its top tier by round 8 and repeated A Year of Perfect Stillness.

So a third rule: **once income outruns the hand, gain power cards, Majors** (it has the energy for them), and use them
for the damage and fear its own cards lack.

## What was tried (seeds 1-50 unless noted; plain look:8:rules3:2 won 4 there)

| Change | Wins / 50 |
|---|---|
| Card-aware rules3 extras (afford, dahan3, defend, stack, newsite, gather) | 3 |
| fearCard=5, fear=2 | 6 |
| Extras + sitesAll=3, guarded=1, fearCard=5, fear=2, unreached=1 | 6 |
| Weights fitted to 150 of its own games | 5 |
| Continuations drawing Majors and gaining cards (with cards=4: 6) | 6 |
| One or three Invader phases ahead | 1 each |
| Play-all off (32 seeds) | 3 (same as with it) |
| Game-ending continuations scored +-100 instead of +-1000 (plain) | 5 |
| **All of the above that helped, with +-100** | **9 (18%)** |
| The same at +-30 | 9 |
| The same at look:16 | 0 of 16 (2 at look:8 on those seeds) |
| Weights refitted on 150 games of the best setting | 5 |
| The best setting with sequential halving | 10 (20%); 8 on a rerun |
| + `cycle` in the continuations only (growth still searched) | 9 |
| + `cycle` deciding growth in the real game (presence still placed by search): **now the default** | **14 (28%)**; seeds 51-150: **18%** against 10% |
| + `cycle` deciding growth and presence placement | 7 |

More search makes it worse, not better (look:16 twice): the evaluation points the wrong way for this spirit, and a
harder search exploits that more. Fitting weights to predict the win does not fix it either: the fit learns what goes
with winning, not what to aim for. What is likely missing is a plan over many rounds (Dahan stacked in defended lands,
cards drawn for damage), which a two-phase search scored by a board evaluation does not find. Candidates: an expert's
notes on a few losses, or a plan-level rule written from them.

The first plan-level rule came from the author's win (reviews/vital-strength-human-seed100.md): growth alternates a
presence into a new land with G2 (range 0) onto it, a sacred site and a card every two rounds. As a rule (`cycle`) the
search still overrode it; deciding growth by the rule outright (LookaheadPolicy.SpiritRulePrompts) nearly doubled the
wins, and the losses moved from time running out (28 -> 18 of 100) to the Blight card. The search still places the
presence (leaving that to the rules too halved the wins). All of this setting is now Vital Strength's default
(SpiritProfiles, SpiritWeights, SpiritRulePrompts): plain `look:8:rules3:2`.

With the plan fixed, more search helps again (before, look:16 made it worse):

| Search | Seeds 1-50 | Seeds 51-150 | Time a game |
|---|---|---|---|
| look:8 | 14 (28%) | 18% | ~25 s |
| look:16 | 18 (36%) | 38% | ~50 s |
| look:32 | 27 (54%) | 50% | 98 s |
| look:64 | 34 (68%) | **64%** | 187 s |

At look:64 the losses are mostly time running out (21 of 36 on 51-150): it now survives but is slow to clear the board.

