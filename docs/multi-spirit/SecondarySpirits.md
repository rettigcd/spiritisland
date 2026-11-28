# Powers where a second spirit makes a decision

(Reference. The earlier plan was to split each of these into one unit per spirit; that was dropped, see `Current-Plan.md`. The tables still list which powers have a second spirit deciding.)

Reference for the multiplayer engine (`docs/multi-player/plan.md`, audit item 1). In multiplayer one player builds a whole action without locks, and the engine replays that action's picks on the live game when it is complete. A power that asks a spirit other than the one playing it (the **secondary spirit**) breaks that, because the playing player's picks cannot include another player's answers. Decided: no player answers for another; each power is split into units that each belong to one spirit (see the plan, audit item 1). This list is the work list for that, and the last section says how each power splits.

It was built by reading every power file that uses `ctx.Other` (`TargetSpiritCtx.Other`, the targeted spirit) and every power that loops over `GameState.Current.Spirits`. Fear and blight cards are not here: they run in the Invader phase through `ForEachSpirit` (about 60 cards), where seat 0 answers for every spirit. A few entries are marked **(verify)** where the code left it unclear.

## How to read the tables

*Self* is the spirit playing the power. *Other* is the target (it can be Self when the power targets yourself).

- **Immediate**: the engine asks Other a question while Self's action is running (a land, a card, a yes or no). This is the case that has to be split into one unit per spirit.
- **Both**: Self and Other each answer, one after the other.
- **Chosen**: Self picks which spirit acts, and that spirit then answers.
- **Deferred**: the power only gives Other an action or modifier. Other's questions come later, inside Other's own action, so nothing special is needed.

## Immediate: Other answers during Self's action

| Power | Spirit | Speed | What Other decides |
|---|---|---|---|
| Blazing Renewal | major | Fast | Land (up to 2 range from Self) to add 2 destroyed presence |
| Entwined Power | major | Fast | Draws a power card and picks which to keep; with the threshold, picks a gift card to give Self (Self also picks one for Other) |
| Unlock the Gates of Deepest Power | major | Fast | Draws 2 major cards, keeps 1; with the threshold, picks play for half cost / play and forget at end of turn / nothing |
| Unrelenting Growth | major | Slow | Land at range 1, which presence to move in, where Wilds go |
| Flow Like Water, Reach Like Air | major | Fast | Which presence to push, where, and which tokens come along |
| Transformative Sacrifice | major | Fast | Which presence to destroy (up to 3), optional extra removal, which minor powers to keep (each played free) |
| Solidify Echoes of Majesty Past | major | Fast | Which adjacent lands get their destroyed presence; with the threshold, reclaim 1 or regain a forgotten unique power |
| Exaltation of the Incandescent Sky | major | Fast | Play a card by paying, then land for 3 damage (Both) |
| Transform to a Murderous Darkness | major | Slow | Which sacred site to turn into badlands |
| Gift of Power | minor | Slow | Draws a minor power and picks it |
| Elemental Boon | minor | Fast | Chooses 3 different elements (Self gains the same ones) |
| Spur on With Words of Fire | minor | Fast | Plays another power card by paying its cost |
| Growth Through Sacrifice | minor | Fast | Land, then remove blight or add presence (both with the threshold) |
| Guardian Serpents | minor | Fast | Land to add a beast |
| Pact of the Joined Hunt | minor | Slow | Land to gather dahan into (and the gather itself) |
| Boon of Growing Power (Keeper) | spirit | Slow | Draws a power card and picks it |
| Mantle of Dread (Shadows) | spirit | Slow | Land to push from (Self does the pushing) |
| Tidal Boon (Ocean) | spirit | Slow | Land and tokens to push |
| Gift of Proliferation (Rampant Green) | spirit | Fast | Where to place presence, within 1 range |
| Boon of Sunshine's Promise, tier 3 (River) | innate | Fast | Which blight to remove from a dahan land |
| Spirits May Yet Dream, tier 2 (Bringer) | innate | Fast | Which element to gain |
| Gift of the Sparking Sky, tiers 2 and 3 (Lightning) | innate | Fast | Draws a minor power and picks it / plays a power card by paying |
| Exaltation of the Storm-Wind, tier 4 (Lightning) | innate | Fast | Which land to push up to 2 explorers from (Both) |
| Gift of Abundance (Downpour) | spirit | Fast | Gain 2 energy or repeat a card (Other); then Self picks the spirit, and that spirit picks the wetland |
| Traveler's Boon (Finder) | spirit | Fast | Which of Self's lands the presence goes to (the target does the moving: done) |
| Absorb Essence (Serpent) | spirit | Fast | Which of Other's presence is absorbed |
| Gift of Flowing Power (Serpent) | spirit | Fast | Play another card or gain fire and water |
| Gift of the Primordial Deeps (Serpent) | spirit | Fast | Draws a minor and picks it, then play it or gain moon and earth |
| Exaltation of the Transforming Flame (Heart) | innate | Fast | Forget a card to gain a card and any element / pay 1 to replace blight with badlands / replace explorer with beast. Both |
| Boon of Watchful Guarding (Eyes Watch) | spirit | Fast | Pay 1 energy to defend 8 instead of 4 (Self picks the land) |
| Exaltation of Tangled Growth (Fathomless Mud) | spirit | Slow | Pay 1 energy to gain a power card, then picks it (Both: Self pays 2) |
| Gift of Searing Heat (Rising Heat) | spirit | Fast | Gain 2 energy, or pay 1 to do 1 damage in a land of theirs (and which land) |
| Gift of Nature's Connection | minor | Fast | Pick 2 energy or 2 of one element, and which element (Self also picks an element) |
| Gift of the Untamed Wild (Lure) | spirit | Slow | Add wilds or replace presence with disease, and the land |
| Boon of Swarming Bedevilment (Many Minds) | spirit | Fast | Which presence to push and where |
| Boon of Ancient Memories (Shifting Memory) | spirit | Slow | Draws a power card; for a major, pay 2 energy or forget a card |
| Share Mentorship and Expertise, tiers 2 to 4 (Shifting Memory) | innate | Fast | Whether to play the gifted card now by paying (Self picks the card) |
| Boon of Reimagining (Starlight) | spirit | Slow | Which card to forget, then draws 6 minors and keeps 2 |
| Fiery Vengeance (Vengeance) | spirit | Fast | Land for 1 fear and 1 damage |
| Slip the Flow of Time (Fractured Days) | innate | Fast | Tier 1: resolves a whole slow power now (any questions it asks); tier 2: reclaims a card; tier 3: plays a card by paying |
| Exaltation of Echoed Steps (Dances) | spirit | Slow | Which presence to push and which tokens go along (Both) |
| Exaltation of Grasping Roots (Ember-Eyed) | spirit | Slow | Land for Wilds (Both) |
| Favors of Story and Season (Hearth) | spirit | Fast | Land to gather up to 3 dahan into |
| Boon of Resilient Power (Towering Roots) | spirit | Slow | Where to add destroyed presence (Self's lands), then draws a power card and picks it |
| Turmoil's Touch (Wandering Voice) | spirit | Slow | Pay 1 energy or discard a card to take a minor power (Both) |
| Boon of Corrupted Blood (Wounded Waters) | spirit | Fast | Land for the damage (and the extra effects if Other is not Self) |

## Chosen: Self picks the spirit, that spirit answers

| Power | Speed | What happens |
|---|---|---|
| Dream of the Untouched Land (major, targets a land) | Fast | Twice, Self picks a spirit, and that spirit places presence on the new board |
| Skies Herald the Season of Return (minor, targets a land) | Fast | Self picks a spirit with presence on the board, which adds a destroyed presence **(checked: no split needed, the other spirit makes no decision: the presence goes in the target land)** |
| Wood Seeks Growth, Humans Seek Freedom, tier 1 (Starlight) | Slow | Self picks a spirit with presence in the land, which draws a power card (see the bug below) |
| Consider a Harmonious Nature, tiers 3 and 4 (Sun) | Fast | Self picks another spirit, which adds a destroyed presence to one of Self's lands (Self may give it energy) |
| Serpent Wakes in Power, tiers 2 and 3 (Serpent, targets yourself) | Slow | Every spirit with absorbed presence places presence within 1, and draws a major power (tier 3) |

## Everyone answers

| Power | Speed | What happens |
|---|---|---|
| The Past Returns Again (Fractured Days) | Fast | Every spirit chooses how much energy to contribute, in turn; Self decides whether to pass the hat again |
| Plague Ships Sail to Distant Ports (major) | Fast | Spirits jointly pay energy or remove disease to remove a fear card. The code asks Self for everyone, with the note "Spirits should decide for themselves" |
| Reach From the Infinite Darkness (Breath of Darkness) | Fast | Self picks presence of any spirit to abduct; the owner of the presence consents or refuses |
| Flowing and Silent Forms Dart By (Shroud) | Fast | Self picks a spirit and a presence to gather. The code asks the *acting* player for the consent, so it is already "Self answers for Other" |
| Draw Towards a Consuming Void (major) | Slow | Self picks which spirit's presence to pull in; no consent asked |

## Deferred: Other only gets an action or modifier

These need nothing from the engine, because Other answers later in its own action: Lightning's Boon, Gift of Strength, Powerstorm, Sky Stretches to Shore, Gift of Twinned Days, Gift of Wind-Sped Steps, Scream Disease Into the Wind, Gift of Furious Might, Exaltation of the Storm-Wind tier 1, Gift of the Sparking Sky tier 1, Gift of Constancy (Other reclaims at Time Passes; see the plan's open question), Favors of Story and Season (the Time Passes reclaim goes to Self).

## No decision by Other

Other only receives something: Encompassing Ward, Gift of Living Energy, Reaching Grasp, Boon of Vigor, Gift of Seismic Energy, Flame's Fury, Gift of the Sunlit Air, Exaltation of Molten Stone, Elemental Teachings (Self chooses the elements), Entwine the Fates of All (Self chooses the land), Exaltation of the Storm-Wind tiers 1 to 3.

## Things noticed on the way

- **Wood Seeks Growth, tier 1** has `if(spiritOptions.Length > 0) return;`, which looks inverted: it returns when there *are* spirits to pick. It is an existing bug, separate from multiplayer.
- **Plague Ships** and **Flowing and Silent Forms** currently have the playing spirit answer for others in the code, so they change too when each spirit answers for itself.
- **Slip the Flow of Time tier 1** is the largest case: Other resolves a whole slow power, so every question that power asks is Other's. Split into units, it becomes the existing `ResolveSlowDuringFast` action queued for Other.
- Cases where the secondary spirit's answer is a real choice about their own board or cards (draw and pick a card, choose which presence to push, choose the land for their own presence) are the cases where the current code, with Self answering for Other, plays least like the card. They are the most valuable to convert first.

## Can the power be split in two?

The idea: Self's power does what needs no answer from Other and what Self itself decides, then queues a second action for Other. Other plays that action later, as one of its own actions, so Other's picks are Other's. The engine already has the mechanism: `Spirit.AddActionFactory` puts an action in a spirit's Fast or Slow menu, and `ISerializableActionFactory` / `ActionFactoryRegistry` saves it. About 15 powers already work this way (the "Deferred" list: `RepeatCardForCost`, `ResolveSlowDuringFast`, `FastSlowAction(PlayCardForCost)`, and so on). Slip the Flow of Time tier 1 is a good example: "Other resolves a slow power now" is exactly `ResolveSlowDuringFast`, so the hardest case in the first-cut rule becomes one that already exists.

**Rule for the split.** Anything with no decision stays in Self's action and happens at once: energy, range boosts, element gains, island mods, damage or fear that needs no choice. Only the part that asks Other something is queued. A range boost must not be queued, because Other may use it before the queued action is played. If Other is Self (a power targeting yourself) the part runs inline, so solo play is unchanged.

Verdicts below: **Yes** means the queued action needs nothing from Self's side except data captured when the power was played (Self's spirit, a threshold that was met, a land Self chose). **Chain** means Self must make a choice that depends on what Other chose, so Other's action queues a follow-up for Self. **Chain (pool)** is a joint payment: each spirit pledges in its own unit into a shared pool.

### Immediate powers

| Power | Verdict | Notes |
|---|---|---|
| Blazing Renewal | Yes | Capture Self (the range anchor) and the threshold. The 2 damage to each Town/City in the chosen land is done by the queued action as Self's power |
| Entwined Power | Chain | The targeting-source change is immediate. Self then picks from the cards Other rejected, so Other's action queues that pick for Self. The gifts are two independent actions, one per spirit |
| Unlock the Gates of Deepest Power | Yes | Capture the threshold |
| Unrelenting Growth | Chain | Self's extra draw depends on Other having placed presence and (with the threshold) on that land |
| Flow Like Water, Reach Like Air | Yes | The +2 range is immediate; the push is queued; capture the threshold |
| Transformative Sacrifice | Yes | Capture the threshold |
| Solidify Echoes of Majesty Past | Chain | Self picks the hub and Defends at once; Other's placements are queued (capturing the hub's adjacent lands); Self's "pay to play the new card" follows Other's choice. The code reads Self's hand after Other's action, which looks like it should be Other's (**verify**) |
| Exaltation of the Incandescent Sky | Yes | Other's whole play-card, make-fast, 3-damage part is queued; Self's part is inline |
| Transform to a Murderous Darkness | Chain | Self's 2 adjacent-land damages (threshold) depend on the land Other chose |
| Gift of Power | Yes | |
| Elemental Boon | Yes, with a timing cost | Other's action chooses the elements and adds them to both spirits (no decision for Self). Self gets them later than today, after any of its own powers it plays first |
| Spur on With Words of Fire | Yes | The energy is immediate; "play another card by paying" is the existing `PlayCardForCost` action |
| Growth Through Sacrifice | Yes | Self destroys its presence first; capture the threshold |
| Guardian Serpents | Yes | Other's action picks the land and adds the beast; its Defend 4 for Self is applied there, no decision |
| Pact of the Joined Hunt | Yes | |
| Boon of Growing Power | Yes | |
| Mantle of Dread | Chain | Other picks the land, then Self does the pushing from it |
| Tidal Boon | Yes | The energy is immediate. Ocean's "move saved Dahan to a coastal land" question is asked of Self inside Other's action, (done: Ocean now saves them in its own later action) |
| Gift of Proliferation | Yes | |
| Boon of Sunshine's Promise, tier 3 | Yes | |
| Spirits May Yet Dream, tier 2 and 3 | Yes | Tier 2 is Self's own choice, tier 3 is Other's |
| Gift of the Sparking Sky, tiers 2 and 3 | Yes | |
| Exaltation of the Storm-Wind, tier 4 | Yes | Self's push inline, Other's queued |
| Gift of Abundance | Yes | Other's gain-energy-or-repeat queued. Self picks which spirit restores presence at once and queues the land pick for that spirit |
| Traveler's Boon | Yes (done) | The target now does the moving, as the card says |
| Absorb Essence | Yes | Self's energy and the check on its absorbed count are immediate; Other picks which presence is absorbed |
| Gift of Flowing Power | Yes | Other's pick is queued; its options already queue a further action |
| Gift of the Primordial Deeps | Yes | |
| Exaltation of the Transforming Flame | Yes | Other's three tiers are independent of Self's |
| Boon of Watchful Guarding | Yes | Self picks the land and Defends 4 at once; Other's "pay 1 to add 4" is queued with that land captured |
| Exaltation of Tangled Growth | Yes | |
| Gift of Searing Heat | Yes | |
| Gift of Nature's Connection | Yes | Self's own element pick is inline |
| Gift of the Untamed Wild | Yes | |
| Boon of Swarming Bedevilment | Yes | The island mod is immediate |
| Boon of Ancient Memories | Yes | |
| Share Mentorship and Expertise, tiers 2 to 4 | Yes | Self picks the card and puts it in Other's hand at once (the queued action needs the card); "play it now", and the repeat that depends on it, are Other's |
| Boon of Reimagining | Yes | |
| Fiery Vengeance | Yes | "Cost to use" is checked when Other's action runs, not when Self plays the card (if Other has no destroyed presence the power does nothing then) |
| Slip the Flow of Time | Yes | Tier 1 is `ResolveSlowDuringFast`; tiers 2 and 3 are Other's reclaim and play |
| Exaltation of Echoed Steps | Yes | |
| Exaltation of Grasping Roots | Yes | |
| Favors of Story and Season | Yes | Other's gather is queued. Its follow-up (3 Dahan among its lands, so energy and Self's Time Passes reclaim) runs at the end of Other's action and needs no decision from Self |
| Boon of Resilient Power | Yes | |
| Turmoil's Touch | Yes | |
| Boon of Corrupted Blood | Yes | |

### Chosen powers

| Power | Verdict | Notes |
|---|---|---|
| Dream of the Untouched Land | Yes | Self picks both spirits at once and queues a placement for each (Self's own placements inline) |
| Skies Herald the Season of Return | No split needed | The other spirit makes no decision: its Destroyed Presence goes in the target land. Only the playing spirit chooses which spirit (tested) |
| Wood Seeks Growth, tier 1 | Yes | Self picks the spirit; the draw is queued for it (after the inverted check is fixed) |
| Consider a Harmonious Nature, tiers 3 and 4 | Yes | Self's energy gift inline |
| Serpent Wakes in Power, tiers 2 and 3 | Yes | One queued action per qualifying spirit |

### Everyone-answers powers

| Power | Verdict | Notes |
|---|---|---|
| The Past Returns Again | Chain (pool) | The spirits pay into one pool in turn, and "pass the hat again" depends on what has been pledged. Split it as a shared pool: each spirit gets a unit in which it pledges its own amount, and if the pool is short Self may queue a further round |
| Plague Ships Sail to Distant Ports | Chain (pool) | Joint payment, same shape as The Past Returns Again: each spirit pledges energy or disease removal in its own unit |
| Reach From the Infinite Darkness | Chain | The owner must consent before Self's abduction goes ahead, and Self's loop then continues. The owner's reply would queue the rest back to Self |
| Flowing and Silent Forms Dart By | Chain | The same consent shape |
| Draw Towards a Consuming Void | Yes | There is no consent, so Self keeps doing it all |

Summary: about 47 Yes, 8 Chain and 2 Chain (pool), plus 6 verify notes (all checked and fixed). The author expects all of them to split into single-spirit units. The Yes group covers every power that only asks Other about Other's own board, cards or energy.

### Costs and risks of the split

1. **Timing.** Other's part happens later in the same phase, not at the moment Self's power resolves. Anything Self does in between does not see the result. The clear cases are the powers that give Self something from Other's choice (Elemental Boon's elements) or tie Self's later powers to it (the Chain group). Nothing in the Yes group changes the board for Self.
2. **Other may already be done with the phase.** Under strict lockstep Other can mark itself done with Fast while Self still has Fast powers to play. A queued action must clear Other's done flag (and notify it) so Other can resolve it, and Other cannot mark itself done while it has a queued action it has not played or declined. The barrier then cannot be crossed with queued actions waiting.
3. **Optional or mandatory.** Most of the cards say "may". Queued actions need a per-action choice: declining is allowed (the player picks Done) or not (a draw that is not optional).
4. **Whose power is it?** `ResolveActionAsync` opens a new `ActionScope` owned by Other, so `ActionIsMyPower`, fear and damage attributed to Self, and "your power" rules (Fiery Vengeance, Blazing Renewal's damage) have to be carried into the queued action explicitly (for example an `OnBehalfOf` spirit on the scope). This is the largest engine change.
5. **Closures cannot be saved.** The save format cannot hold a lambda (the codebase replaced `TimePassesAction.Once` for that reason). So the queued action is a tag plus a JSON array of captured data (Self's seat, a threshold flag, a land label, a card), with the code in a registered static method per power. That is a small class or registry entry for each of about 45 powers.
6. **Replay.** A queued action is just an action Other builds later and commits like any other, so the optimistic commit and rejection rules apply to it with no change. What it checks (the land has Dahan, Other has destroyed presence) is checked at that later time, against the state then.

