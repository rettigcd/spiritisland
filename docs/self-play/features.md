# Features: describing options by what they do, not by what they are

Status: **reviewed by the author (2026-12-23).** Sections 1, 2 and 3.1 are coded (`LandFeatures`, `EffectTally`). The aim is a player that does not depend on per-spirit or
per-card rules, so that it can judge a spirit it has never seen (goal 3) and so that expert iteration (plan.md) has
something to generalize from.

**Why.** Every gain since 2026-12-12 came from a rule tied to one spirit or card (`bank`, `afford`, `cycle`). The
learned parts that saw only whole-board totals (evaluation fits, the rollout copier) did worse than those rules. A rule
about "Vanish Softly Away on the land that just built" says nothing about a spirit nobody has played. A rule about
"remove Invaders from a land that will Build, when that Build can still be stopped" does.

**Source.** The author's answers to a six-step interview (2026-12-23), kept close to their words. Status of each item:
**have** (already recorded or computed), **small** (a few lines on state the engine exposes), **engine** (needs new
engine or runner work).

## 1. Per land: how much does this land need attention?

| # | Feature | Author's reasoning | Status |
|---|---|---|---|
| 1.1 | Ravage due here (face-up Ravage card matches) | "Ravage coming" is urgent | have (`LandSnapshot` `r`) |
| 1.2 | Build due here (card matches, and a Town or Explorer is there to build) | "Build coming" | have (`bu`) |
| 1.3 | Explore due here | "Explore coming" | small: next Explore card vs. the land |
| 1.4 | Damage the Ravage would deal: Explorers 1, Towns 2, Cities 3 | basis for 1.5, 1.6 | small |
| 1.5 | Defend now, and Defend still needed to cancel the damage (1.4 minus Defend) | defense tracking | have `df`; the gap is small |
| 1.6 | Dahan here, and whether they survive the Ravage to counterattack | "Dahan can handle it" | have `d`; survival is small |
| 1.7 | Invader count here (cost of fixing it later) | "cheap to fix later" | have `e`, `tw`, `c` |
| 1.8 | **Defendable:** I can add Defend here (in range of my presence, with a card or innate that gives Defend) | "can I do something about it" | engine: needs a reach-and-effect check per card |
| 1.9 | My presence or sacred site here at risk | "threatens my presence" | have `p` |
| 1.10 | Blight here, and whether this Ravage adds blight | preventing blight | have `b`; "adds blight" is small |
| 1.11 | **Cascade:** a Ravage on a blighted land would blight again and cascade into a neighbor | "especially bad" | small: neighbors are in `adj` |
| 1.12 | **Coastal (exterior)**: Explores arrive here whatever I do | "we can't stop explores there" | small: `IsCoastal` |
| 1.13 | **Stoppable (interior):** no Town or City among the neighbors means no Explore here; so killing the neighboring building stops it | "focus on interior spaces where we can stop explores" | small: from `adj` and token counts |

Reading of 1.12 and 1.13 together: coastal Invaders are the least valuable to chase, because new ones keep arriving;
interior ones are worth more, because removing the Town or City that feeds them ends the spread.

## 2. Whole game: how much does blight matter right now?

| # | Feature | Author's reasoning | Status |
|---|---|---|---|
| 2.1 | Blight left on the card | "the closer we are to running out, the more important" | have (`pool`) |
| 2.2 | Blight card flipped | "avoiding blight is the most important thing" | have (`flipped`, `poolFlipped`) |
| 2.3 | Early-game allowance: about one blight per player is acceptable | "allows a user to take more long term actions" | small: round number against blight taken |
| 2.4 | Terror Level, and what it blocks | | have (`block`) |

Blight should be a tradeoff, not a ban: early, a card or growth that saves a blight may cost more than the blight does.

## 3. Per card play: what did it do, and where?

Cards are code, not data: a card declares only its cost, elements, speed, range and target filter
(`ActionFactories/PowerCard.cs`); the effect is a C# method. So the effects are **measured, not declared**.

The engine fires an event for every piece added, removed or moved, with the piece, the land, the count and a reason
(`Tokens/Events/`: `RemoveReason` has Removed, Destroyed, MovedFrom, Abducted and others). A search rollout already
runs a play, so the events can be summed per play.

| # | Feature | Author's reasoning | Status |
|---|---|---|---|
| 3.1 | Measured effect of an option: Invaders destroyed, moved, or left a land with a Ravage or Build due or an interior land; Dahan added, moved, lost; Defend added; Ravage damage cut, blight prevented; energy, cards, fear | | **have** (`EffectTally`, written per option as `effects` under `SELFPLAY_DECISIONS`). Built differently from the plan: no piece events are needed. The board is compared at consecutive decisions, counting only changes between two decisions in one round's Growth, Fast or Slow phase (never across the Invader phase). An option's effect is the mean, over its continuations, of what the spirit's actions did until the horizon, so it includes what the continuation policy did next; destroyed and removed are not told apart |
| 3.2 | Weight of 3.1 by the land it landed on (the land features of section 1) | "hits an urgent land" | **have**, inside 3.1: Invaders that left or arrived in lands with a Ravage or Build due, Ravage damage cut, lands no longer blighting |
| 3.3 | Town or City killed counts above an Explorer | "kills a Town or City" | **have**, inside 3.1: destroyed and moved are counted by class, and the urgent-land numbers are weighted by attack (Explorer 1, Town 2, City 3) |
| 3.4 | Elements given | "gives elements" | have (card `Elements`) |
| 3.5 | Speed counts only if a Fast play stops a specific Ravage or Build visible this round; otherwise zero | "otherwise, speed doesn't matter" | small: speed, plus 1.1 and 1.2 on the target |
| 3.6 | Cost against energy | | have |

A measured effect depends on the policy that plays the rest of the play, so a good card on a bad land looks the same as
on a good one unless 3.2 supplies the difference. That is why the land features carry the weight.

## 4. Growth: which option?

| # | Feature | Author's reasoning | Status |
|---|---|---|---|
| 4.1 | Presence placed on the board (new land, or toward an urgent one) | "preferred: it reveals tracks and extends control" | small |
| 4.2 | Track slot reached (energy, card, element); what the next slot gives | "reach the next track slot" | small |
| 4.3 | Energy gained matters only when a specific card needs it | "only when energy is needed for a specific card" | engine: which card is the plan? |
| 4.4 | Cards gained matter when the hand has no answer to the board | "when you have no way of dealing with a situation" | engine: depends on 5.1 |
| 4.5 | Reclaim is the weakest unless 5.2 | "needed to periodically refresh" | small, with 5.2 |

## 5. Can I answer the board? (hand and discard)

| # | Feature | Author's reasoning | Status |
|---|---|---|---|
| 5.1 | For each urgent land (1.1, 1.2, 1.10): does a card in hand reach it (range, target filter, speed) and do something about it? | "no way of dealing with a situation from your hand" | engine: reach per card; effect by 3.1 |
| 5.2 | The same for each card in the discard pile or in play: a Reclaim that restores the one card that answers a coming problem is worth taking even with cards left in hand | "reclaim can also restore a card that will answer a board problem without all cards running out" | engine |
| 5.3 | Hand size | | have (`hand`, `cards`) |

"The hand has run out" is the limit case of 5.1 and 5.2, not a separate rule.

## 6. Readiness: what this round sets up for later rounds

The author's examples: move 3 Dahan into a land this round so next round's escalation triggers; make a sacred site
this round because next round's Reclaim will leave no time to build the one a card needs; place presence this round so
a land is in range next round. All three are the same pattern: a card or action has a **precondition**, and something
done now moves the game closer to it. The measure is the **distance to the precondition**, for each card I could play
next round (hand, and discard if I will Reclaim).

**Why the search misses this today.** Its rollouts play the rest by `rules3`, which carries out no plan: it does not
move the Dahan next round or play the escalation card. A setup therefore looks worth nothing, and the search
underrates exactly these lines (see the second open question in plan.md). Readiness features are how to value a
setup without the rollout having to play the follow-up.

Two kinds of precondition:

| # | Feature | Source | Status |
|---|---|---|---|
| 6.1 | **Reach:** the lands a card could target next round if presence stood where it will after this round's growth (range from presence, or from a sacred site) | declared: the card's target attribute, range and filter | small |
| 6.2 | **Sacred site:** a card that needs a sacred site in range, and whether one will exist when it is played; includes the Reclaim case (what a Reclaim round leaves no time to build) | declared | small |
| 6.3 | **Elements and cost:** thresholds an innate needs, against the elements the tracks and cards in play will give; energy next round against the cost of the card wanted | declared (`Elements`, `Cost`, innate tiers) | have `TiersMet`; the forecast is small |
| 6.4 | **Escalation and "if at least N" bonuses** (Dahan or Invader counts, pieces in the land) | in the card's code, not declared | engine: test-play the card on a copy of the board and see whether the bonus happened (an extra piece event); the gap to the threshold is the readiness |
| 6.5 | **Readiness value:** score the board at the start of next round, with 6.1-6.4 as inputs, so a model can learn how much readiness is worth | | engine |

Declared preconditions (6.1-6.3) are cheap and generic. Code preconditions (6.4) cost a rollout per card per land, so
they come second, and only for the cards in hand that matter.

**What the model must not learn.** If readiness is trained on searches whose rollouts never played the follow-up, it
learns that readiness is worth nothing. The labels have to come from games where the follow-up is played: the author's
own games, or searches whose rollouts use the readiness features themselves.

**Not included: a stored plan.** A plan ("goal: card Y on land Z next round") would need memory across rounds. Readiness
features are tried first; plan memory only if they are not enough.

## What exists today

The evaluation (`LookaheadPolicy.Features`) holds whole-board totals: `blight`, `ravage`, `build`, `dahan`,
`presence`, `flipped`, `pool`, `block`, `fear`, `guarded`, `unreached`, `hand`, `energy`, `bank`, and so on. A per-land
snapshot per round is recorded under `SELFPLAY_FEATURES` (`LandSnapshot`). Searched decisions, with each option's score,
are recorded under `SELFPLAY_DECISIONS`. Neither records the effects of a play.

## Build order

1. Write the per-land features (section 1, with section 2) as one vector per land, from the engine, not the snapshot.
2. Record the measured effect of every searched play (3.1) beside the decision, so a model has both.
3. Fit a small model with a hidden layer, so it can learn combinations ("a Build is coming here, and I can still stop
   it"). A linear fit can't.
4. Check on River first, because the right answer is known: do the learned weights favor pushing and destroying
   Invaders where the Build can still be stopped?
5. Add 4 and 5 (growth, hand and discard) once 3.1 exists.
6. Add declared readiness (6.1-6.3); code readiness (6.4) and the readiness value (6.5) last. Check on a spirit whose
   plays need setup (the author's examples: Dahan for an escalation, a sacred site before a Reclaim).

## The test

- **Held-out spirits:** train on about 30 spirits and score the rest. A rule is only evidence of understanding if it
  helps a spirit that was not in the training set. This is also the spirit reviewer's measure (goal 3).
- **Baseline:** `rules3` with no per-spirit code, and the current per-spirit rules for comparison. The existing rules stay
  as a baseline and as a teacher; no new per-spirit rule is added while this runs.
- **Readable:** the learned weights should be checkable against the author's account (for River: remove or push Invaders
  where a Build can still be stopped). A model that fits the search's choices but cannot be read is not trusted for
  new spirits.

## Open questions

- Is 3.1 measured under the search's own continuation (`rules3`) or under a fixed neutral policy? The first matches
  what the search does; the second keeps the effect independent of the policy.
- How is "the specific card energy is for" (4.3) found without a per-card rule? Probably the most expensive card in hand
  that is not yet payable, which is what `bank` already uses.
- 1.8 and 5.1 need a "could this card do something here" test. Running the card on a copy of the state is the general
  way; it costs a rollout per card per land.
- Where do readiness labels (section 6) come from, if search rollouts do not play the follow-up? The author's games, or
  rollouts that use readiness themselves; the first is scarce, the second is circular.
