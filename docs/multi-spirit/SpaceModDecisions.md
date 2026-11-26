# Space mods that ask a spirit a question

Found by scanning every class in the source projects that implements a space hook (`IModifyAddingToken`, `IModifyRemovingToken`,
`IHandleTokenAdded`, `IHandleTokenRemoved`, `ISkipRavages`, `ISkipBuilds`, `ISkipExploreTo`, `ISkipExploreFrom`,
`IConfigRavages`, `IReactToLandFear`, `IReactToLandDamage`, `IAdjustDamageTo...`, `IHandleSpaceDefended`,
`IHandleInvaderDamaged`, `IConfigureMyActions`) and looking for a `Select`, `SelectAlways`, `SelectText`, `SelectNumber`,
`UserSelectsFirstText` or `Cmd...ActAsync(spirit)` call. 117 classes implement a hook; 30 of them ask a spirit something.

**Why it matters.** A mod that fires inside a power and asks a spirit *other than the one running the power* is a decision by a
second spirit in the middle of an action, the same case as `ctx.Other` questions. Under the current direction (one multi-spirit
action passed to whichever spirit must decide, see `Current-Plan.md`) these mods just ask the spirit that must answer, so they need
no rulings of their own. This list is for checking that the replay can reach each of them.

**How I read it.** "Fires on" is what the hook is gated on, as read in the code. Where I only know the hook type and did not
read the gate, it says so. This scan covers space mods and island mods. It does not cover spirit mods
(`IModifyAvailableActions`, `IHandleActivatedActions`), and it only finds classes that list the hook interface directly.

## A. Asks the spirit that owns the mod, whoever caused the trigger

The owner is fixed when the mod is created. If another spirit's action (or the Invader phase) triggers the hook, the owner is
asked in the middle of someone else's action.

| Mod (card) | Hook | Fires on | Asks |
|---|---|---|---|
| Choke the Land With Green (Rampant Green) | skip Ravage/Build | Invader phase (gate not read) | owner: stop it by destroying 1 presence? |
| Lands Hostile to Humanity (Keeper) | configure Ravage | Invader phase (gate not read) | owner: use the Sacred Site as Badlands? |
| Sweltering Exhaustion (Rising Heat) | skip Ravage/Build | Invader phase (gate not read) | owner: stop it? |
| Skip an Invader action (`SkipAnyInvaderAction`, made by e.g. Solidify Echoes, Incandescent Sky, Infestation of Venomous Spiders) | skip Ravage/Build/Explore | Invader phase | the spirit that made it: stop which action? |
| Warn of Impending Conflict (Hearth) | configure Ravage | Invader phase (gate not read) | owner: have Dahan go early? |
| Keep Watch for New Incursions (Hearth) | token added | any Invader added | owner: apply damage to the added Invaders? |
| Terror of a Slowly Unfolding Plague (Vengeance) | removing token | Disease stopping a Build where the owner has presence | owner: allow the Build? |
| Frightful Shadows Elude Destruction (Shadows) | removing token | the Shadows' presence being destroyed (once per round) | owner: push it instead? |
| Fear Pushes Invaders (Shadows) | land fear | Fear generated in a land (gate not read) | owner: which Invader, pushed where |
| Drowning (Ocean) | token added | a Dahan added to an Ocean land | (Tidal Boon's save-the-Dahan question is handled: Ocean gets its own action later. Drowning itself asks nothing.) |
| Swarm to Victory (Thunderspeaker) | token removed | Dahan destroyed, only during the Invader phase | owner: which presence to destroy |
| Hold the Island Fast, two mods (Stone) | removing token | Blight taken from the box or card in a land with Stone's presence; presence being destroyed by Blight or events | Stone: pay Energy to choose where Blight comes from / to save presence |
| Consider a Harmonious Nature, tier 1 (Sun) | adding token | any Blight being added (no gate on whose power) | owner: destroy 1 presence instead? |
| Bargain of Coursing Paths | token added | pieces added or moved into a marked land | owner: move them to which land? |
| Vengeance of the Dead | token removed | a Town, City or Dahan destroyed in the target land (any action) | the power's owner: apply 1 damage per token in which land? |
| Sleep and Never Waken | token removed | Explorers destroyed (gate not read) | the power's owner: which Explorer to remove |
| Cleaning Up Messes Is a Drag (Grinning Trickster) | token removed | Blight removed (gate not read) | owner: destroy which presence? |

## B. Asks "the owner of the action" or the mod's owner, gated on its own Powers

These ask a mod owner or the owner of the action, gated on its own Powers. They are fine when the owner plays the action. When
another spirit does part of the owner's Power, they ask the owner while another spirit's choices are being made.

| Mod | Hook | Gate | Asks |
|---|---|---|---|
| Gift of Furious Might, one-time damage boost (Devouring Teeth) | damage from Spirit Powers | `scope.Owner` | the scope owner: apply 3 more damage? |
| A Real Flair for Discord (Grinning Trickster) | token added | `spirit.ActionIsMyPower` | owner: pay 1 Energy for more Strife? |
| Intensify Through Understanding (Shifting Memory) | adding/removing token, damage, defend | `_spirit.ActionIsMyPower` | owner: boost it? |
| Intensify Air / Water (Shifting Memory) | configure my actions | installs a hook in every action the owner owns; when a push or gather in that action ends it asks (so it includes a target's pushes in a queued action) | owner: boost 1 more move? |
| Sense of Pending Disaster (Russia level 2) | removing token | `scope.Owner ?? FindSpirit()` | the scope owner or a board's spirit: push the Explorer where? |

## C. Asks a fixed seat or "a spirit on the board"

| Mod | Hook | Asks |
|---|---|---|
| Blight cascade (`BlightToken`) | token added/removed | `Spirits[0]`: which land the Blight cascades to |
| Invaders skip 1 Board (Dream of the Untouched Land) | skip Ravage/Build/Explore | `Spirits[0]`: which board to skip |
| All Things Weaken (blight card) | token added | `board.FindSpirit()`: which presence to destroy |
| Sweden, Mining Rush (adversary) | token added (ravage Blight) | `board.FindSpirit()`: where to place a Town |
| Scotland, coastal Blight (adversary) | removing/adding token | `board.FindSpirit()`: which Blight to remove |
| Habsburg, bonus land damage (adversary) | configure Ravage | `ctx.Self`: where to add a Town (gate not read) |

## What this suggests

- **Group A** and **B** ask a mod owner during someone else's action or the Invader phase: with an action passed to the spirit that must
  decide, each asks its owner at that point.
- **Group C** is "seat 0 / any spirit answers for a board": a known multiplayer question in its own right.
