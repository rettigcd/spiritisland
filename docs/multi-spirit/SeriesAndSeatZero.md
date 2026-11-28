# Powers and cards that run in series, and who answers when no spirit is playing

Read from the code on the `spirit-fixes` branch. For the plan in `Current-Plan.md` (one action passed to whichever spirit must
decide): the pass-the-hat actions, the `ForEachSpirit` cards and the Invader-phase prompts are where several spirits could answer at once,
and the "seat 0" places are where one spirit answers for all.

## 1. Pass-the-hat actions

Spirits are asked one after another to put something into a shared pool, and the action goes round again until the pool is full or
they give up. Seat order decides who is asked first. These could be done by all spirits at once.

| Action | Where | What is pooled | Who is asked, in what order |
|---|---|---|---|
| The Past Returns Again (Fractured Days card) | `JaggedEarth/Spirits/FracturedDays/Cards/ThePastReturnsAgain.cs`, `GetEnergyFromEachSpirit` | N Energy (N = players) | Each spirit in seat order, how much to give (0 up to what is left); the card player is then asked "Pass the hat again?" until it is met or it gives up. Nothing is paid until it is met. |
| Plague Ships Sail to Distant Ports (Nature Incarnate major) | `NatureIncarnate/Major/PlagueShipsSailToDistantPorts.cs`, `PayToRemoveFearCard_Imp` | 3 Energy per player, a Disease is worth 3 | **The card player answers for everyone**: it picks, in a loop, which spirit pays 1 Energy or which Disease is removed, until the cost is met or it says Done (the code comment says spirits should decide for themselves). The Energy is taken at once, even if the cost is not met. |
| Untended Land Crumbles (Jagged Earth blight card) | `JaggedEarth/Blight/UntendedLandCrumbles.cs`, `JointlyPayEnergy` | 3 Energy per board, to stop the Blight on that board | Spirits in seat order, round robin, each says how much to pay, until 3 is paid. Run once for each board, one board after another. |

Related but not a hat: the same boards offer "or jointly destroy 1 presence on the board": the board's spirit (`ctx.Self`) picks which spirit destroys.

**Shared pool, spirits pick one by one.** Each spirit in seat order takes a card out of a pool, so the later spirits have fewer cards to choose from.

| Action | Where | Pool |
|---|---|---|
| Aid from Lesser Spirits (blight, Branch and Claw) | `BranchAndClaw/Blight/AidFromLesserSpirits.cs` | players + 1 Minor Power Cards |
| Shattered Fragments of Power (blight, Nature Incarnate) | `NatureIncarnate/Blight/ShatteredFragmentsOfPower.cs` | players + 2 Major Power Cards |

## 2. Where seat 0 answers for everyone

Hard-coded `Spirits[0]` (the first spirit asks and answers):

| Where | What it asks | When |
|---|---|---|
| `SpiritIsland/Tokens/BlightToken.cs` (cascade) | Which adjacent land the cascading Blight goes to. **Changed 2026-11-27: asked of the spirit of the board the Blight is on** (`Board.FindSpirit()`), no longer seat 0 | Whenever Blight is added to a land that already has Blight (ravage, powers, blight cards) |
| `JaggedEarth/Major/DreamOfTheUntouchedLand.cs` (`InvadersSkip1Board`) | Which board is skipped. **Changed 2026-11-27: asked of the spirit that played the card** (saved with the mod; an older save falls back to seat 0) | Invader phase, when the skip fires |
| `SpiritIsland/CommandBeasts.cs` (`gameState.Spirits[0].Mods.Add`) | Not a prompt: the Command Beasts mod is attached to seat 0 | Setup |

**A board's spirit** (`Board.FindSpirit()`): the spirit with the same index as the board, falling back to seat 0 when there are
more boards than spirits ([BoardExtesnsion.cs](SpiritIsland/Extensions/BoardExtesnsion.cs)). This already is "the spirit whose board it is".
It answers for:

| Where | What it asks |
|---|---|
| `BoardCtx.Self` (every `ForEachBoard` fear level and blight card) | All the choices inside the board action (which land, which pieces) |
| `EachActiveLand` (`SpiritIsland/Cmds/EachActiveLand.cs`) | Not a prompt (acts on every matching land), but the board's spirit is the actor for the damage, strife and similar |
| `A Pall Upon the Land` (blight) and `Untended Land Crumbles` (blight) | Which spirit destroys its presence on the board; the code comment says it should be "a parallel decision where a spirit volunteers" |
| Sweden, Mining Rush (`SwedenHeavyMining.cs`) | Where to place a Town after ravage Blight |
| France, Fear Pushes Explorers (`FranceFearPushesExplorers.cs`) | Where to push an Explorer removed by a fear card (`scope.Owner`, else the board spirit) |
| Scotland, coastal Blight (`ScotlandCoastalBlightCheckToken.cs`) | Which Blight to remove |
| Habsburg Monarchy, Migratory Herders (`HabsurgBuilder.cs`) | Which Town to gather into each land matching the Build card |
| Habsburg Mining Expedition (`HabsburgMiningExpedition.cs`) | Which piece to upgrade when ravage Blight is added |
| Russia, Escalation (`Russia.cs`) | Where to add 2 Explorers on its board |
| Russia level 2, Sense of Pending Disaster (`Russia_Level2_SenseOfPendingDisasterMod.cs`) | Where to push an Explorer instead of destroying it (`scope.Owner`, else the board spirit) |
| All Things Weaken (blight, `AllThingsWeaken.cs`) | Which presence to destroy when Blight is added |

Other places where the playing spirit (or whoever runs the action) picks another spirit's pieces:

- Plague Ships Sail to Distant Ports: the card player decides which spirit pays Energy (see section 1).

- Draw Towards a Consuming Void (`DrawTowardsAConsumingVoid.cs`): `ctx.Self` picks which spirit's presence moves.
- Reach From the Infinite Darkness (`ReachFromTheInfiniteDarkness.cs`): the playing spirit picks any spirit's presence; the owner then consents.
- Space mods that ask the mod owner while someone else acts: see `SpaceModDecisions.md` (groups A to C).

## 3. Ravage: where the series are and who is asked

- **The engine runs lands one after another** (`RavageEngine.ActivateCard`: `foreach ravageSpace: await DoAllRavagesOn1Space`).
  The ravage itself asks no spirit anything; every prompt in it comes from a mod or a Blight effect.
- **Mods that ask a spirit around a ravage** (all from `SpaceModDecisions.md`):
  Choke the Land With Green (skip a Ravage/Build by destroying presence), Sweltering Exhaustion (skip), `SkipAnyInvaderAction`
  (Solidify Echoes, Incandescent Sky, Infestation of Venomous Spiders), Lands Hostile to Humanity (Sacred Site as Badlands),
  Warn of Impending Conflict (Dahan go early), Terror of a Slowly Unfolding Plague (allow the Build), Swarm to Victory
  (Dahan destroyed, Invader phase), Frightful Shadows Elude Destruction, Hold the Island Fast (Blight and presence),
  Drowning, Vengeance of the Dead, Habsburg bonus land damage, Russia Sense of Pending Disaster, Scotland, Sweden, All Things Weaken.
- **Dependence between lands (limits doing ravages in parallel):** Blight added by a ravage can cascade into an adjacent land, and
  `BlightToken` asks seat 0 where it goes; presence destroyed by Blight changes what other ravages see (Choke, Hold the Island Fast).
  Ravages in lands that do not touch each other and have no such mod are independent.

## 4. Everything that uses `ForEachSpirit`

`EachSpirit` (`SpiritIsland/Cmds/EachSpirit.cs`) loops over `gameState.Spirits` in seat order and runs the command for each, each in a
new action scope. 44 files use it: 30 fear cards, 13 blight cards and `GameCmd` (the extension method `ForEachSpirit`).

"via helper" below means the level reaches `ForEachSpirit` through a shared property in the same file, not directly in the level.

**Shared state between the spirits:** `AllDifferent()` ("each player chooses a different land") keeps one set of lands already picked, so
the spirits cannot be asked at once without coordinating it: Dahan Enheartened L2-3, Dahan Raid L1-3, Dahan Attack L2-3, Discord L1-3,
Spreading Timidity L2-3, Belief Takes Root L3. `Dahan Reclaim Fishing Grounds` does the same by hand (a loop over spirits with a
shrinking list of lands) and is not a `ForEachSpirit`. Other levels pick independently, but two spirits can pick the last piece of a kind
(for example both remove the only Town); the later pick then fails or has nothing.

### Fear cards

**Belief Takes Root** (Basegame)

- L1 (via helper): Defend 2 in all lands with Presence.
- L2: Defend 2 in all lands with Presence. Each Spirit gains 1 Energy per Sacred Site they have in lands with Invaders.
- L3: Each player chooses a different land and removes up to 2 Health worth of Invaders per Presence there.

**Dahan Enheartened** (Basegame)

- L1: Each player may Push 1 Dahan from a land with Invaders or Gather 1 Dahan into a land with Invaders.
- L2: Each player chooses a different land. In chosen lands: Gather up to 2 Dahan, then 1 Damage if Dahan are present.
- L3: Each player chooses a different land. In chosen lands: Gather up to 2 Dahan, then 1 Damage per Dahan present.

**Dahan Raid** (Basegame)

- L1: Each player chooses a different land with Dahan. 1 Damage there.
- L2: Each player chooses a different land with Dahan. 1 Damage per Dahan there.
- L3: Each player chooses a different land with Dahan. 2 Damage per Dahan there.

**Emigration Accelerates** (Basegame)

- L1: Each player removes 1 Explorer from a Coastal land.
- L2: Each player removes 1 Explorer/Town from a Coastal land.
- L3: Each player removes 1 Explorer/Town from any land.

**Fear Of The Unseen** (Basegame)

- L1: Each player removes 1 Explorer/Town from a land with Sacred Site.
- L2: Each player removes 1 Explorer/Town from a land with Presence.
- L3: Each player removes 1 Explorer/Town from a land with Presence, or 1 City from a land with Sacred Site.

**Isolation** (Basegame)

- L1: Each player removes 1 Explorer/Town from a land where it is the only Invader.
- L2: Each player removes 1 Explorer/Town from a land with 2 or fewer Invaders.
- L3: Each player removes an Invader from a land with 2 or fewer Invaders.

**Retreat** (Basegame)

- L1: Each player may Push up to 2 Explorer from an Inland land.
- L2: Each player may Push up to 3 Explorer/Town from an Inland land.
- L3: Each player may Push any number of Explorer/Town from one land.

**Seek Safety** (Basegame)

- L1: Each player may Push 1 Explorer into a land with more Town/City than the land it came from.
- L2: Each player may Gather 1 Explorer into a land with Town/City, or Gather 1 Town into a land with City.
- L3: Each player may remove up to 3 Health worth of Invaders from a land without City.

**Tall Tales Of Savagery** (Basegame)

- L1: Each player removes 1 Explorer from a land with Dahan.
- L2: Each player removes 2 Explorer or 1 Town from a land with Dahan.
- L3 (via helper): Remove 2 Explorer or 1 Town from each land with Dahan. Then, remove 1 City from each land with at least 2 Dahan.

**Trade Suffers** (Basegame)

- L1 (via helper): Invaders do not Build in lands with City.
- L2: Each player may replace 1 Town with 1 Explorer in a Coastal land.
- L3: Each player may replace 1 City with 1 Town or 1 Town with 1 Explorer in a Coastal land.

**Wary Of The Interior** (Basegame)

- L1: Each player removes 1 Explorer from an Inland land.
- L2: Each player removes 1 Explorer/Town from an Inland land.
- L3: Each player removes 1 Explorer/Town from any land.

**Dahan Attack** (BranchAndClaw)

- L1: Each player removes 1 Explorer from a land with Dahan.
- L2: Each player chooses a different land with Dahan. 1 Damage per Dahan there.
- L3: Each player chooses a different land with Town/City. Gather 1 Dahan into that land. Then 2 Damage per Dahan there.

**Dahan Threaten** (BranchAndClaw)

- L1: Each player adds 1 Strife in a land with Dahan.
- L2: Each player adds 1 Strife in a land with Dahan. For the rest of this turn, Invaders have -1 health per Strife to a minimum of 1.
- L3: Each player adds 1 Strife in a land with Dahan. In every land with Strife, 1 Damage per Dahan.

**Depart The Dangerous Land** (BranchAndClaw)

- L1: Each player removes 1 Explorer from a land with Beast, Disease or at least 2 Dahan.
- L2: Each player removes 1 Explorer/Town from a land with Beast, Disease or at least 2 Dahan.
- L3: Each player removes up to 4 health worth of Invaders from a land with Beast, Disease or at least 2 Dahan.

**Discord** (BranchAndClaw)

- L1 (via helper): Each player adds 1 Strife in a different land with at least 2 Invaders.
- L2 (via helper): Each player adds 1 Strife in a different land with at least 2 Invaders. Then each Invader takes 1 Damage per Strife it has.
- L3: Each player adds 1 Strife in a different land with at least 2 Invaders. Then, each Invader with Strife deals Damage to other Invaders in that land.

**Flee The Pestilent Land** (BranchAndClaw)

- L1: Each player removes 1 Explorer/Town from a land with Disease.
- L2: Each player removes up to 3 health of Invaders from a land with Disease or 1 Explorer from an inland land.
- L3: Each player removes up to 5 health of Invaders from a land with Disease or 1 Explorer/Town from an inland land.

**Panic** (BranchAndClaw)

- L1: Each player adds 1 Strife in a land with Beast/Disease/Dahan.
- L2: Each player adds 1 Strife in a land with Beast/Disease/Dahan. For the rest of this turn, Invaders have -1 health per Strife to a minimum of 1.
- L3: Each player adds 1 Strife to an Invader. For the rest of this turn, Invaders have -1 health per Strife to a minimum of 1.

**Panicked By Wild Beasts** (BranchAndClaw)

- L1: Each player adds 1 Strife in a land with or adjacent to Beast.
- L2: Each player adds 1 Strife in a land with or adjacent to Beast. Invaders skip their normal Explore and Build in lands with Beast.
- L3: Each player adds 1 Strife in a land with or adjacent to Beast. Invaders skip all normal actions in lands with Beast.

**Plan For Departure** (BranchAndClaw)

- L1: Each player may gather 1 Town into a Coastal land.
- L2: Each player may gather 1 Explorer/Town into a Coastal land. Defend 2 in all Coastal lands.
- L3: Each player may gather 2 Explorer/Town into a Coastal land. Defend 4 in all Coastal lands.

**Too Many Monsters** (BranchAndClaw)

- L1: Each player removes 1 Explorer/Town from a land with Beast.
- L2: Each player removes 1 Explorer and 1 Town from a land with Beast or 1 Explorer from a land adjacent to Beast.
- L3: Each player removes 2 Explorer and 2 Town from a land with Beast or 1 Explorer/Town from a land adjacent to Beast.

**Tread Carefully** (BranchAndClaw)

- L1: Each player may choose a land with Dahan or adjacent to at least 5 Dahan. Invaders do not Ravage there this turn.
- L2: Each player may choose a land with Dahan or adjacent to at least 3 Dahan. Invaders do not Ravage there this turn.
- L3: Each player may choose a land with Dahan or adjacent to Dahan. Invaders do not Ravage their this turn.

**Unrest** (BranchAndClaw)

- L1: Each player adds 1 Strife to a Town.
- L2: Each player adds 1 Strife to a Town. For the rest of this turn, Invaders have -1 health per Strife to a minimum of 1.
- L3: Each player adds 1 Strife to an Invader. For the rest of this turn, Invaders have -1 health per Strife to a minimum of 1.

**Angry Mobs** (FeatherAndFlame)

- L1: Each player may replace 1 Town with 2 Explorer. 1 Fear per player who does.
- L2 (via helper): destroy 1 Explorer/Town per 2 Explorer.
- L3 (via helper): destroy 1 Invader per 2 Explorer.

**Mimic The Dahan** (FeatherAndFlame)

- L1: Each player removes 1 Explorer/Town from a land with 2 or more Dahan.
- L2: Each player replaces 1 Explorer/Town with 1 Dahan in a land with 2 or more Dahan.
- L3: Each player replaces 1 Explorer/Town with 1 Dahan in a land with Dahan, or adjacent to 3 or more Dahan.

**Spreading Timidity** (FeatherAndFlame)

- L1: Each player chooses a land to Isolate.
- L2: Each player chooses a different land to Isolate. Also, Defend 2 in those lands.
- L3: Each player chooses a different land to Isolate. Also, Defend 4 in those lands.

**Nerves Fray** (JaggedEarth)

- L1: Each player adds 1 Strife in a land not matching a Ravage Card.
- L2: Each player adds 2 Strife in a single land not matching a Ravage Card.
- L3: Each player adds 2 Strife in a single land not matching a Ravage Card. 1 Fear per player.

**Theological Strife** (JaggedEarth)

- L1 (via helper): Each player adds 1 Strife in a land with Presence.
- L2: Each player adds 1 Strife in a land with Presence. Each Spirit gains 1 Energy per Sacred Site they have in lands with Invaders.
- L3: Each player adds 1 Strife in a land with Presence. Then, each Invader with Strife deals Damage to other Invaders in its land.

**Dahan Gain The Edge** (NatureIncarnate)

- L1: Each player chooses a different land with Dahan. In Each: Defend 2
- L2: Each player chooses a different land with Dahan. In Each: 1 Damage and Defend 3.
- L3: Each player chooses a diffferent land with Dahan. In Each: 2 Damage and Defend 4.

**Restlessness** (NatureIncarnate)

- L1: Each player Pushes up to 1 Explorer/Town from a land not matching a Build card.
- L2: Each player Pushes up to 3 Explorer/Town from a land not matching a Build card.
- L3: Each player Removes up to 3 Explorer/Town from a land not matching a Build card.

**Struggles Over Farmland** (NatureIncarnate)

- L1: Each player Adds 1 Strife in a land with Blight.
- L2: Each player Adds 1 Strife to a Town or Adds 1 Strife in a land with Blight.
- L3: Each player Adds 1 Strife. In each land with Blight, 1 Invader with Strife does Damage to other Invaders.

### Blight cards

- **Downward Spiral** (Basegame): At the start of each Invader Phase each Spirit destorys 1 of their presence.
- **Memory Fades To Dust** (Basegame): At the start of each Invader Phase each Spirit Forgets a Power or destroys 1 of their presence.
- **Back Against The Wall** (BranchAndClaw): Every Spirit Phase each Spirit gains +1 Energy and +1 Card Play.
- **Erosion Of Will** (BranchAndClaw): Add 2 fear per player.  Each Spirit: Destroy 1 presence.  Lose 1 energy.
- **Tipping Point** (BranchAndClaw): Each Spirit: Destroy 3 presence.
- **Power Corrodes The Spirit** (JaggedEarth): Each Invader Phase: Each Spirit Destroys 1 of their presence if they have 3 or more Power Cards in play, or have a Power Card in play costing 4 or more (printed) Energy.
- **Strong Earth Shatters Slowly** (JaggedEarth): Immediately, Each player adds 1 blight (from this card) to a land adjacent to blight.
- **Unnatural Proliferation** (JaggedEarth): Immediately: Each Spirit adds 1 presence to a land with their presence.  On Each Board: Add 1 dahan to a land with dahan, and 2 city to the land with fewest town/city (min.1).
- **Attenuated Essence** (NatureIncarnate): Each Invader Phase: Each Spirit with at least 5 Presence on the island Destroys 1 Presence.
- **Burn Brightest Before The End** (NatureIncarnate): Immediately: Each Spirit Adds 1 Presence to one of their lands or removes 1 Presence from their Presence Tracks.
- **Slow Dissolution Of Will** (NatureIncarnate): Immediately: Each Spirit chooses one of Badlands, Beast, or Wilds. Each Invader Phase: Each Spirit Replaces 1 Presence with their chosen type of Spirit Token.
- **Slow Dissolution Of Will Mod** (NatureIncarnate): the Each Invader Phase part of Slow Dissolution of Will (each Spirit replaces 1 Presence with its chosen token)
- **The Boarder Of Life And Death** (NatureIncarnate): Now and Each Invader Phase (until this card is replaced): Each Spirit with at least 2 Presence on the island Destroys 1 Presence and may discard a Power Card to gain 1 Energy

### Other users

- `GameCmd` in `SpiritIsland`: the extension `ForEachSpirit(this IActOn<Spirit> action)` that creates the `EachSpirit`.
