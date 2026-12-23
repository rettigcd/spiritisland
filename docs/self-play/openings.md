# Openings

Best opening per spirit, from the beam search over the first three rounds (`--openings --opening-rounds 3`), one search per
game seed; counts are seeds. "Growth" is the group of growth actions taken; "presence" is where each presence came from
(the land is taken out); "cards" are the cards played that round (an empty round plays none). "gain" is how many invader
cards the best line survives beyond the rollout policy's own opening (clearly: by more than 2 standard errors).

## A Spread of Rampant Green

12 seeds; the best opening beats the policy's own by +7.19 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 8/12 Gain 3 Energy / Gain Power Card; 4/12 Place Presence(1) / Play 1 extra Card this turn | 0.8 x 1 energy, 0.6 x 1 cardplay, 0.4 x Place Presence(2,JungleOrWetland) | 0.5 x Gift of Proliferation, 0.4 x Fields Choked With Growth, 0.2 x Stem the Flow of Fresh Water, 0.1 x Overgrow in a Night |
| 2 | 11/12 Place Presence(1) / Play 1 extra Card this turn; 1/12 Reclaim All / Gain Power Card | 0.8 x 2 cardplay, 0.8 x 2 energy, 0.7 x plant energy | 0.6 x Stem the Flow of Fresh Water, 0.6 x Overgrow in a Night, 0.5 x Gift of Proliferation, 0.2 x Fields Choked With Growth, 0.1 x Disorienting Landscape |
| 3 | 5/12 Place Presence(1) / Play 1 extra Card this turn; 4/12 Reclaim All / Gain Power Card | 0.4 x 2 energy, 0.2 x 2 cardplay, 0.2 x 3 cardplay | 0.6 x Fields Choked With Growth, 0.3 x Overgrow in a Night, 0.3 x Stem the Flow of Fresh Water, 0.2 x Gift of Proliferation, 0.1 x Teeming Rivers |

## Breath of Darkness Down Your Spine

12 seeds; the best opening beats the policy's own by +7.63 invader cards on average, clearly in 10 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 8/12 Place Presence(1) / Add or Move Incarna to Presence / 1 piece Escapes / Gain Energy Equal to Card Plays; 4/12 Gain Power Card / Place Presence(3) / 2 pieces Escape | 0.4 x Moveonepresence.png |  |
| 2 | 8/12 Place Presence(1) / Add or Move Incarna to Presence / 1 piece Escapes / Gain Energy Equal to Card Plays; 4/12 Gain Power Card / Place Presence(3) / 2 pieces Escape | 0.4 x Moveonepresence.png, 0.1 x BoDDYS- on A3 | 0.2 x Swallowed by the Endless Dark, 0.2 x Reach from the Infinite Darkness, 0.1 x Terror of the Hunted, 0.1 x Here There Be Monsters, 0.1 x Emerge from the Dread Night Wind |
| 3 | 12/12 Place Presence(1) / Add or Move Incarna to Presence / 1 piece Escapes / Gain Energy Equal to Card Plays | 0.2 x 3 cardplay, 0.1 x Moveonepresence.png | 0.4 x Swallowed by the Endless Dark, 0.3 x Reach from the Infinite Darkness, 0.3 x Terror of the Hunted |

## Bringer of Dreams and Nightmares

12 seeds; the best opening beats the policy's own by +1.97 invader cards on average, clearly in 6 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 7/12 Gain 2 Energy / Place Presence(4,DahanOrInvaders); 4/12 Gain Power Card / Place Presence(1) | 0.7 x 2 cardplay, 0.2 x air energy | 0.8 x Dreams of the Dahan, 0.4 x Call on Midnight's Dream, 0.2 x Predatory Nightmares, 0.2 x Dread Apparitions, 0.1 x Steam Vents |
| 2 | 5/12 Gain 2 Energy / Place Presence(4,DahanOrInvaders); 4/12 Gain Power Card / Place Presence(1) | 0.5 x 2 cardplay, 0.2 x air energy, 0.1 x BoDaN on A7 | 0.6 x Call on Midnight's Dream, 0.6 x Dread Apparitions, 0.2 x Predatory Nightmares, 0.1 x Entrancing Apparitions, 0.1 x Haunted by Primal Memories |
| 3 | 5/12 Reclaim All / Gain Power Card; 4/12 Gain 2 Energy / Place Presence(4,DahanOrInvaders) | 0.4 x 3 cardplay, 0.2 x 2 cardplay, 0.1 x 3 energy | 0.5 x Dread Apparitions, 0.3 x Call on Midnight's Dream, 0.2 x Dreams of the Dahan, 0.2 x Predatory Nightmares, 0.1 x Indomitable Claim |

## Dances Up Earthquakes

12 seeds; the best opening beats the policy's own by +1.93 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 6/12 Place Presence(3) / Accelerate or Delay / Reclaim(1); 5/12 Reclaim All / Add Presence or Gain Major | 0.5 x DUE on A7, 0.5 x Gather 1 Dahan | 0.2 x Rumblings Portend a Greater Quake |
| 2 | 8/12 Place Presence(3) / Accelerate or Delay / Reclaim(1); 3/12 Gain Power Card / Place Presence(1) | 0.2 x Gather 1 Dahan, 0.2 x moon,fire | 0.3 x Inspire a Winding Dance, 0.2 x Rumblings Portend a Greater Quake, 0.1 x Haunted by Primal Memories, 0.1 x Quicken the Earth's Struggles |
| 3 | 4/12 Place Presence(3) / Accelerate or Delay / Reclaim(1); 4/12 Reclaim All / Add Presence or Gain Major | 0.2 x moon,fire, 0.2 x +1 Impending, 0.2 x Moveonepresence.png | 0.3 x Inspire a Winding Dance, 0.3 x Exaltation of Echoed Steps, 0.2 x Rumblings Portend a Greater Quake, 0.1 x Haunted by Primal Memories, 0.1 x Call to Ferocity |

## Devouring Teeth Lurk Underfoot

12 seeds; the best opening beats the policy's own by +47.46 invader cards on average, clearly in 10 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 11/12 Place Presence(2) / Gain 3 Energy; 1/12 Gain Power Card / Place Presence(1) | 0.8 x fire energy, 0.2 x 2 cardplay | 0.6 x Ferocious Rampage, 0.3 x Herd Towards the Lurking Maw, 0.1 x Rain of Blood, 0.1 x Gift of Furious Might |
| 2 | 10/12 Place Presence(2) / Gain 3 Energy; 1/12 Gain Power Card / Place Presence(1) | 0.8 x 2 cardplay, 0.2 x fire energy, 0.1 x animal energy | 1.0 x Mark Territory with Scars and Teeth, 0.5 x Ferocious Rampage, 0.2 x Gift of Furious Might, 0.1 x Twilight Fog Brings Madness, 0.1 x Herd Towards the Lurking Maw |
| 3 | 10/12 Reclaim All / Place Presence(0); 2/12 Place Presence(2) / Gain 3 Energy | 0.9 x animal energy, 0.1 x fire energy => A8 | 0.6 x Gift of Furious Might, 0.5 x Ferocious Rampage, 0.5 x Mark Territory with Scars and Teeth, 0.3 x Herd Towards the Lurking Maw, 0.1 x Rain of Blood |

## Downpour Drenches The World

12 seeds; the best opening beats the policy's own by +1.26 invader cards on average, clearly in 10 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 9/12 Place Presence(2) / Place Presence(2) / Gain Elements(Water,Water) / Discard 2 Power Cards; 3/12 Gain Power Card / Place Presence(3) / Gain 1 Energy | 0.6 x Moveonepresence.png, 0.2 x water energy | 0.1 x Foundations Sink Into Mud, 0.1 x Dark Skies Loose a Stinging Rain, 0.1 x Gnawing Rootbiters |
| 2 | 12/12 Place Presence(2) / Place Presence(2) / Gain Elements(Water,Water) / Discard 2 Power Cards | 0.2 x Moveonepresence.png, 0.2 x water energy => A1, 0.2 x water energy => A3 | 0.2 x Dark Skies Loose a Stinging Rain, 0.2 x Unbearable Deluge, 0.1 x Gift of Abundance |
| 3 | 5/12 Place Presence(2) / Place Presence(2) / Gain Elements(Water,Water) / Discard 2 Power Cards; 4/12 Gain Power Card / Place Presence(3) / Gain 1 Energy | 0.3 x 2 cardplay, 0.2 x Moveonepresence.png, 0.1 x water energy => A4 | 0.5 x Unbearable Deluge, 0.1 x Dark Skies Loose a Stinging Rain, 0.1 x Teeming Rivers, 0.1 x Favor of the Sun and Star-Lit Dark |

## Ember-Eyed Behemoth

12 seeds; the best opening beats the policy's own by +2.75 invader cards on average, clearly in 12 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 7/12 Gain Power Card / Place Presence(1) / Gain 3 Energy / Discard a Power Card with fire; 4/12 Place Presence(3,JungleOrPresence) / Place Presence(0) | 0.4 x 1 energy, 0.2 x The Behemoth Rises, 0.1 x 2,fire energy | 0.2 x Exaltation of Grasping Roots |
| 2 | 8/12 Gain Power Card / Place Presence(1) / Gain 3 Energy / Discard a Power Card with fire; 4/12 Place Presence(3,JungleOrPresence) / Place Presence(0) | 0.3 x The Behemoth Rises, 0.3 x 1 energy, 0.2 x 2,fire energy | 0.1 x Exaltation of Grasping Roots, 0.1 x Surging Lahar, 0.1 x Blazing Intimidation |
| 3 | 8/12 Gain Power Card / Place Presence(1) / Gain 3 Energy / Discard a Power Card with fire; 4/12 Place Presence(3,JungleOrPresence) / Place Presence(0) | 0.2 x 1 energy, 0.2 x The Behemoth Rises, 0.2 x 2 cardplay | 0.4 x Blazing Intimidation, 0.1 x Surging Lahar, 0.1 x Terrifying Rampage |

## Eyes Watch from the Trees

12 seeds; the best opening beats the policy's own by +83.17 invader cards on average, clearly in 12 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 8/12 Place Presence(2) / Place Presence(0); 4/12 Gain Power Card / Place Presence(3) / Gain 1 Energy | 0.8 x 2 cardplay, 0.6 x air energy, 0.2 x 1 energy | 0.5 x Mysterious Abductions, 0.2 x Whispered Guidance Through the Night, 0.1 x Eerie Noises and Moving Trees |
| 2 | 10/12 Place Presence(2) / Place Presence(0); 1/12 Reclaim All / Gain Power Card / Gain 1 Energy | 0.7 x 3 cardplay, 0.5 x plant energy, 0.3 x air energy | 0.8 x Whispered Guidance Through the Night, 0.7 x Eerie Noises and Moving Trees, 0.6 x Boon of Watchful Guarding, 0.1 x Rain of Blood, 0.1 x Mysterious Abductions |
| 3 | 7/12 Reclaim All / Gain Power Card / Gain 1 Energy; 3/12 Place Presence(2) / Place Presence(0) | 0.2 x plant energy, 0.2 x 3 cardplay, 0.1 x 4 cardplay | 0.6 x Boon of Watchful Guarding, 0.5 x Mysterious Abductions, 0.5 x Eerie Noises and Moving Trees, 0.5 x Whispered Guidance Through the Night, 0.1 x Shadows of the Burning Forest |

## Fathomless Mud of the Swamp

12 seeds; the best opening beats the policy's own by +65.26 invader cards on average, clearly in 12 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 12/12 Place Presence(1) / Place Presence(1) | 1.0 x 2 cardplay, 0.9 x plant energy, 0.1 x earth energy | 0.7 x Open Shifting Waterways, 0.5 x Exaltation of Tangled Growth, 0.2 x Foul Vapors and Fetid Muck |
| 2 | 10/12 Place Presence(1) / Place Presence(1); 2/12 Gain Power Card / Place Presence(2) / Gain 2 Energy | 0.8 x earth energy, 0.8 x 2 energy, 0.2 x 3 cardplay | 0.8 x Intractable Thickets and Thorns, 0.6 x Foul Vapors and Fetid Muck, 0.2 x Open Shifting Waterways, 0.1 x Sucking Ooze, 0.1 x Exaltation of Tangled Growth |
| 3 | 10/12 Reclaim All / Place Presence(0); 2/12 Place Presence(1) / Place Presence(1) | 0.8 x 3 cardplay, 0.2 x 2 energy, 0.1 x earth energy | 1.0 x Foul Vapors and Fetid Muck, 0.9 x Intractable Thickets and Thorns, 0.8 x Exaltation of Tangled Growth, 0.2 x Open Shifting Waterways, 0.1 x Sucking Ooze |

## Finder Of Paths Unseen

12 seeds; the best opening beats the policy's own by +1.52 invader cards on average, clearly in 12 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 7/12 Place Presence(1) / Play 1 extra Card this turn; 5/12 Place Presence / Gain 2 Energy | 0.6 x earth energy, 0.2 x sun energy | 0.3 x Traveler's Boon, 0.2 x Paths Tied by Nature, 0.2 x A Circuitous and Wending Journey, 0.1 x Ways of Shore and Heartland |
| 2 | 5/12 Place Presence / Gain 2 Energy; 5/12 Place Presence(1) / Play 1 extra Card this turn | 0.3 x +1 Card PLay, 0.2 x sun energy, 0.2 x Open the Ways | 0.3 x Traveler's Boon, 0.3 x Ways of Shore and Heartland, 0.2 x A Circuitous and Wending Journey, 0.2 x Offer Passage Between Worlds, 0.2 x Paths Tied by Nature |
| 3 | 6/12 Place Presence / Gain 2 Energy; 4/12 Place Presence(1) / Play 1 extra Card this turn | 0.4 x +1 Card PLay, 0.2 x 1,moon energy, 0.1 x earth energy | 0.4 x Ways of Shore and Heartland, 0.3 x A Circuitous and Wending Journey, 0.2 x Aid From the Spirit-Speakers, 0.2 x Paths Tied by Nature, 0.2 x Offer Passage Between Worlds |

## Fractured Days Split the Sky

12 seeds; the best opening beats the policy's own by +1.26 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 10/12 Gain Elements(Moon) / Gain Power Card / Place Presence(2) / Gain Time(1)x2 / Play 2 extra Cards this turnx2; 2/12 Gain Elements(Air) / Reclaim All / Gain Time(2) | 0.3 x 1 cardplay, 0.1 x Gain Time(1)x2, 0.1 x FDStS on A2 | 0.2 x Absolute Stasis |
| 2 | 11/12 Gain Elements(Moon) / Gain Power Card / Place Presence(2) / Gain Time(1)x2 / Play 2 extra Cards this turnx2; 1/12 Gain Elements(Air) / Reclaim All / Gain Time(2) |  | 0.1 x The Past Returns Again |
| 3 | 12/12 Gain Elements(Moon) / Gain Power Card / Place Presence(2) / Gain Time(1)x2 / Play 2 extra Cards this turnx2 | 0.2 x FDStS on A2, 0.2 x 1 cardplay, 0.1 x 1 energy | 0.6 x Absolute Stasis, 0.5 x The Past Returns Again, 0.1 x Pour Time Sideways |

## Grinning Trickster Stirs Up Trouble

12 seeds; the best opening beats the policy's own by +6.11 invader cards on average, clearly in 9 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 10/10 Lose 1 Energy / Reclaim All / MovePresence(1) | 0.9 x Place Presence(2), 0.3 x Gain Energy Equal to Card Plays, 0.3 x Push1dahan | 0.8 x Impersonate Authority, 0.7 x Incite the Mob, 0.4 x Unexpected Tigers, 0.3 x Overenthusiastic Arson, 0.1 x Sucking Ooze |

## Heart of the Wildfire

12 seeds; the best opening beats the policy's own by +16.61 invader cards on average, clearly in 12 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 8/12 Place Presence(1) / Gain 2 Energy / Energy for Fire; 4/12 Gain Power Card / Place Presence(3) | 1.0 x fire | 0.6 x Asphyxiating Smoke, 0.2 x Threatening Flames, 0.1 x Flame's Fury, 0.1 x Flash-Fires |
| 2 | 9/12 Place Presence(1) / Gain 2 Energy / Energy for Fire; 2/12 Reclaim All / Gain Power Card / Gain 1 Energy | 0.6 x 2 cardplay, 0.2 x fire energy, 0.1 x HotW on A7 | 0.2 x Threatening Flames, 0.2 x Flash-Fires, 0.2 x Asphyxiating Smoke, 0.2 x Flame's Fury, 0.1 x Disorienting Landscape |
| 3 | 8/12 Place Presence(1) / Gain 2 Energy / Energy for Fire; 2/12 Reclaim All / Gain Power Card / Gain 1 Energy | 0.3 x 2 cardplay, 0.3 x 3 cardplay, 0.2 x fire energy | 0.5 x Flame's Fury, 0.4 x Threatening Flames, 0.2 x Asphyxiating Smoke, 0.2 x Flash-Fires, 0.1 x Strangling Firevine |

## Hearth Vigil

12 seeds; the best opening beats the policy's own by +27.07 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 10/12 Place Presence(2) / Gain 3 Energy; 2/12 Gain Power Card / Place Presence(3,Dahan) | 0.5 x 1,sun energy, 0.5 x 2 cardplay | 0.6 x Surrounded by the Dahan, 0.4 x Call to Vigilance, 0.2 x Coordinated Raid, 0.1 x Favors of Story and Season, 0.1 x Here There Be Monsters |
| 2 | 7/12 Place Presence(2) / Gain 3 Energy; 3/12 Gain Power Card / Place Presence(3,Dahan) | 0.4 x 2 cardplay, 0.3 x air energy, 0.2 x 2 energy | 0.6 x Coordinated Raid, 0.3 x Favors of Story and Season, 0.2 x Call to Vigilance, 0.2 x Surrounded by the Dahan, 0.1 x Weep for What is Lost |
| 3 | 8/12 Place Presence(2) / Gain 3 Energy; 4/12 Reclaim All / Place Presence(0) | 0.4 x air energy, 0.2 x 3 cardplay, 0.2 x 1,sun energy | 0.6 x Surrounded by the Dahan, 0.4 x Favors of Story and Season, 0.3 x Call to Vigilance, 0.2 x Coordinated Raid, 0.1 x Indomitable Claim |

## Keeper of the Forbidden Wilds

12 seeds; the best opening beats the policy's own by +29.51 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 10/12 Reclaim All / Gain 1 Energy; 2/12 Gain 1 Energy / Place Presence(3,PresenceOrWilds) | 0.2 x sun energy |  |
| 2 | 10/12 Gain 1 Energy / Place Presence(3,PresenceOrWilds); 2/12 Reclaim All / Gain 1 Energy | 0.7 x 2 cardplay, 0.2 x sun energy, 0.1 x Gain Power Card | 0.8 x Towering Wrath, 0.8 x Boon of Growing Power |
| 3 | 5/12 Gain 1 Energy / Place Presence(3,PresenceOrWilds); 5/12 Reclaim All / Gain 1 Energy | 0.2 x 2 cardplay, 0.2 x sun energy, 0.1 x KotFW on A8 | 0.1 x Sacrosanct Wilderness, 0.1 x Enticing Splendor |

## Lightning's Swift Strike

16 seeds; the best opening beats the policy's own by +6.41 invader cards on average, clearly in 15 of 16.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 15/16 Gain 3 Energy / Place Presence(1); 1/16 Place Presence(2) / Place Presence(0) | 1.0 x 3 cardplay, 0.1 x 4 cardplay | 0.8 x Raging Storm, 0.7 x Lightning's Boon, 0.7 x Harbingers of the Lightning |
| 2 | 12/16 Gain 3 Energy / Place Presence(1); 4/16 Reclaim All / Gain Power Card / Gain 1 Energy | 0.6 x 4 cardplay, 0.1 x 1 energy, 0.1 x LSS on A8 | 0.9 x Shatter Homesteads, 0.4 x Harbingers of the Lightning, 0.3 x Lightning's Boon, 0.2 x Raging Storm, 0.1 x Call to Migrate |
| 3 | 7/16 Reclaim All / Gain Power Card / Gain 1 Energy; 5/16 Gain 3 Energy / Place Presence(1) | 0.2 x 4 cardplay, 0.2 x 5 cardplay, 0.1 x LSS on A7 | 0.5 x Shatter Homesteads, 0.3 x Harbingers of the Lightning, 0.2 x Lightning's Boon, 0.1 x Flow Downriver, Blow Downwind, 0.1 x Raging Storm |

## Lure of the Deep Wilderness

12 seeds; the best opening beats the policy's own by +9.80 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 12/12 Gain Moon, Air or Plant / Gain 2 Energy | 1.1 x Place Presence(4,Inland), 0.7 x 2 cardplay, 0.2 x 2 energy | 0.8 x Gift of the Untamed Wild, 0.7 x Perils of the Deepest Island, 0.3 x Swallowed by the Wilderness, 0.2 x Softly Beckon Ever Inward, 0.1 x Shadows of the Burning Forest |
| 2 | 12/12 Gain Moon, Air or Plant / Gain 2 Energy | 0.6 x Place Presence(4,Inland), 0.3 x animal energy, 0.2 x 2 energy | 0.7 x Swallowed by the Wilderness, 0.7 x Softly Beckon Ever Inward, 0.2 x Perils of the Deepest Island, 0.1 x Gift of the Untamed Wild |
| 3 | 7/11 Gain Moon, Air or Plant / Gain 2 Energy; 4/11 Reclaim All / Gain 1 Energy | 0.3 x Place Presence(4,Inland), 0.1 x 3 cardplay, 0.1 x 2 energy | 0.2 x Softly Beckon Ever Inward, 0.2 x Swallowed by the Wilderness, 0.2 x Perils of the Deepest Island, 0.1 x Teeming Rivers, 0.1 x Gift of the Untamed Wild |

## Many Minds Move as One

12 seeds; the best opening beats the policy's own by +1.97 invader cards on average, clearly in 12 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 10/12 Place Presence and Beast / Gain 1 Energy / Gather 1 Token; 2/12 Place Presence(1) / Place Presence(0) | 0.5 x 2 cardplay, 0.3 x 1 energy, 0.2 x Pay2ForExtraPlay | 0.6 x Ever-Multiplying Swarm, 0.2 x Guide the Way on Feathered Wings, 0.2 x A Dreadful Tide of Scurrying Flesh, 0.2 x Pursue With Scratches, Pecks, and Stings |
| 2 | 11/12 Place Presence(1) / Place Presence(0); 1/12 Place Presence and Beast / Gain 1 Energy / Gather 1 Token | 0.6 x 3 cardplay, 0.4 x Pay2ForExtraPlay, 0.4 x 2 cardplay | 0.8 x Boon of Swarming Bedevilment, 0.8 x Pursue With Scratches, Pecks, and Stings, 0.3 x A Dreadful Tide of Scurrying Flesh, 0.2 x Ever-Multiplying Swarm, 0.1 x Guide the Way on Feathered Wings |
| 3 | 6/12 Reclaim All / Gain Power Card; 5/12 Place Presence(1) / Place Presence(0) | 0.3 x 3 cardplay, 0.2 x Pay2ForExtraPlay, 0.2 x 1 energy | 0.6 x A Dreadful Tide of Scurrying Flesh, 0.4 x Pursue With Scratches, Pecks, and Stings, 0.4 x Guide the Way on Feathered Wings, 0.2 x Boon of Swarming Bedevilment, 0.2 x Ever-Multiplying Swarm |

## Ocean's Hungry Grasp

12 seeds; the best opening beats the policy's own by +18.22 invader cards on average, clearly in 9 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 8/12 Gain 1 Energy / Place in Ocean / Place in Ocean; 4/12 Push Presence from Ocean / Gain Power Card / Place Presence(1,coastal) | 0.9 x 2 cardplay, 0.1 x moon energy | 0.2 x Call of the Deeps, 0.2 x Tidal Boon, 0.2 x Swallow the Land-Dwellers |
| 2 | 6/12 Push Presence from Ocean / Gain Power Card / Place Presence(1,coastal); 6/12 Gain 1 Energy / Place in Ocean / Place in Ocean | 0.8 x 2 cardplay, 0.2 x 3 cardplay, 0.1 x water energy | 0.6 x Swallow the Land-Dwellers, 0.5 x Call of the Deeps, 0.2 x Grasping Tide, 0.2 x Tidal Boon |
| 3 | 6/12 Gain 1 Energy / Place in Ocean / Place in Ocean; 5/12 Push Presence from Ocean / Gain Power Card / Place Presence(1,coastal) | 0.5 x 3 cardplay, 0.2 x 2 cardplay, 0.2 x 4 cardplay | 0.6 x Grasping Tide, 0.3 x Call of the Deeps, 0.2 x Swallow the Land-Dwellers, 0.2 x Tidal Boon, 0.1 x Gnawing Rootbiters |

## Relentless Gaze of the Sun

12 seeds; the best opening beats the policy's own by +12.29 invader cards on average, clearly in 8 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 6/11 Reclaim All / Add up to 3 Destroyed Presence - Range 1; 5/11 Gain Energy an additional time / Move up to 3 Presence together | 0.5 x 2,sun energy, 0.3 x 1 cardplay, 0.2 x Gain Power Card | 0.9 x Unbearable Gaze, 0.2 x Focus the Sun's Rays, 0.1 x Twilight Fog Brings Madness, 0.1 x Wither Bodies, Scar Stones, 0.1 x Blinding Glare |
| 2 | 6/9 Gain Energy an additional time / Move up to 3 Presence together; 3/9 Reclaim All / Add up to 3 Destroyed Presence - Range 1 | 0.6 x 3,fire energy, 0.3 x 2 cardplay, 0.3 x Gain Power Card | 0.4 x Wither Bodies, Scar Stones, 0.4 x Blinding Glare, 0.3 x Unbearable Gaze, 0.3 x Focus the Sun's Rays, 0.1 x Unleash a Torrent of the Self's Own Essence |
| 3 | 2/3 Gain Energy an additional time / Move up to 3 Presence together; 1/3 Reclaim All / Add up to 3 Destroyed Presence - Range 1 | 0.7 x 1 cardplay | 0.7 x Focus the Sun's Rays, 0.3 x Blinding Glare |

## Rising Heat of Stone and Sand

12 seeds; the best opening beats the policy's own by +31.23 invader cards on average, clearly in 10 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 9/12 Place Presence(3,MountainOrSands) / Place Presence(3,MountainOrSands); 3/12 Gain Power Card / Place Presence(1) / Gain 2 Energy | 1.4 x 2 cardplay, 0.2 x earth energy | 0.6 x Gift of Searing Heat, 0.6 x Stinging Sandstorm, 0.2 x Sweltering Exhaustion, 0.2 x Call on Herders for Aid |
| 2 | 8/12 Place Presence(3,MountainOrSands) / Place Presence(3,MountainOrSands); 2/12 Reclaim All / Gain Power Card / Gain 1 Energy | 0.8 x 3 cardplay, 0.3 x earth energy, 0.3 x 2 cardplay | 0.2 x Sweltering Exhaustion, 0.2 x Stinging Sandstorm, 0.2 x Call on Herders for Aid, 0.1 x Visions of Fiery Doom, 0.1 x Gift of Searing Heat |
| 3 | 11/12 Place Presence(3,MountainOrSands) / Place Presence(3,MountainOrSands); 1/12 Reclaim All / Gain Power Card / Gain 1 Energy | 0.7 x 5 cardplay,fire, 0.6 x 4 cardplay, 0.2 x 2 cardplay | 0.5 x Sweltering Exhaustion, 0.5 x Gift of Searing Heat, 0.4 x Call on Herders for Aid, 0.4 x Stinging Sandstorm, 0.1 x Devouring Ants |

## River Surges in Sunlight

16 seeds; the best opening beats the policy's own by +2.38 invader cards on average, clearly in 16 of 16.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 13/16 Place Presence(1) / Place Presence(1); 3/16 Gain Power Card / Place Presence(2) | 1.0 x 2 cardplay, 0.6 x 2 energy, 0.2 x RSiS on A5 | 0.6 x Boon of Vigor, 0.5 x Wash Away, 0.4 x Flash Floods, 0.4 x River's Bounty |
| 2 | 14/16 Place Presence(1) / Place Presence(1); 2/16 Reclaim All / Gain Power Card / Gain 1 Energy | 0.8 x 2 cardplay, 0.6 x 3 cardplay, 0.1 x RSiS on A5 | 0.5 x Flash Floods, 0.5 x River's Bounty, 0.4 x Wash Away, 0.3 x Boon of Vigor, 0.1 x Sunset's Fire Flows Across the Land |
| 3 | 10/16 Reclaim All / Gain Power Card / Gain 1 Energy; 5/16 Place Presence(1) / Place Presence(1) | 0.2 x reclaim 1, 0.1 x RSiS on A5, 0.1 x 3 cardplay | 0.8 x Wash Away, 0.6 x River's Bounty, 0.4 x Boon of Vigor, 0.4 x Flash Floods, 0.1 x Infinite Vitality |

## Serpent Slumbering Beneath the Island

12 seeds; the best opening beats the policy's own by +2.28 invader cards on average, clearly in 12 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 7/12 Reclaim All / MovePresence(1); 5/12 Gain Power Card / Gain 1 Energy | 1.5 x Place Presence(3,No Blight), 0.7 x Gain 4 Energy, 0.6 x fire energy | 0.7 x Elemental Aegis, 0.4 x Gift of the Primordial Deeps, 0.2 x Absorb Essence, 0.1 x Gift of Flowing Power, 0.1 x Visions of Fiery Doom |
| 2 | 6/10 Reclaim All / MovePresence(1); 4/10 Gain Power Card / Gain 1 Energy | 0.7 x Place Presence(3,No Blight), 0.5 x 2 cardplay, 0.1 x any energy | 0.6 x Elemental Aegis, 0.2 x Absorb Essence, 0.1 x Sucking Ooze, 0.1 x Gift of Flowing Power, 0.1 x Gift of the Primordial Deeps |
| 3 | 4/4 Reclaim All / MovePresence(1) | 0.5 x Place Presence(3,No Blight), 0.5 x 2 cardplay | 0.5 x Absorb Essence, 0.2 x Gift of the Primordial Deeps, 0.2 x Purifying Flame, 0.2 x Elemental Aegis, 0.2 x Gnawing Rootbiters |

## Shadows Flicker Like Flame

12 seeds; the best opening beats the policy's own by +21.47 invader cards on average, clearly in 10 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 9/12 Place Presence(3) / Gain 3 Energy; 3/12 Gain Power Card / Place Presence(1) | 0.9 x 2 cardplay, 0.1 x 1 energy | 0.6 x Mantle of Dread, 0.5 x Crops Wither and Fade, 0.3 x Favors Called Due |
| 2 | 12/12 Place Presence(3) / Gain 3 Energy | 0.5 x 3 cardplay, 0.3 x 1 energy, 0.1 x 2 cardplay | 0.8 x Concealing Shadows, 0.7 x Favors Called Due, 0.4 x Crops Wither and Fade, 0.2 x Mantle of Dread, 0.1 x Favor of the Sun and Star-Lit Dark |
| 3 | 8/12 Reclaim All / Gain Power Card; 4/12 Place Presence(3) / Gain 3 Energy | 0.2 x 1 energy, 0.2 x 3 cardplay, 0.1 x 3 energy | 0.8 x Concealing Shadows, 0.5 x Mantle of Dread, 0.4 x Crops Wither and Fade, 0.2 x Favors Called Due, 0.1 x Weep for What is Lost |

## Sharp Fangs Behind the Leaves

12 seeds; the best opening beats the policy's own by +2.17 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 7/12 Gain Power Card / Gain 1 Energy; 5/12 Reclaim All / Lose 1 Energy / Gain Power Card | 1.2 x Place Presence(3,BeastOrJungle), 0.4 x animal energy, 0.3 x 3 cardplay | 0.6 x Too Near the Jungle, 0.5 x Terrifying Chase, 0.4 x Teeth Gleam From Darkness, 0.2 x Prey on the Builders, 0.1 x Entrancing Apparitions |
| 2 | 6/8 Reclaim All / Lose 1 Energy / Gain Power Card; 2/8 Gain Power Card / Gain 1 Energy | 1.1 x Place Presence(3,BeastOrJungle), 0.4 x Gain 3 Energy, 0.2 x plant energy | 0.6 x Too Near the Jungle, 0.6 x Terrifying Chase, 0.4 x Teeth Gleam From Darkness, 0.1 x Gift of Constancy, 0.1 x Teeming Rivers |

## Shifting Memory Of Ages

12 seeds; the best opening beats the policy's own by +1.58 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 11/12 Gain Power Card / Place Presence(2); 1/12 Place Presence(1) / Gain 2 Energy | 0.6 x 2 cardplay, 0.4 x 1 energy, 0.2 x Gain 9 Energy | 0.3 x Study the Invaders' Fears, 0.2 x Elemental Teachings, 0.2 x Share Secrets of Survival, 0.1 x Manifest Incarnation, 0.1 x Bloodwrack Plague |
| 2 | 7/12 Place Presence(1) / Gain 2 Energy; 3/12 Gain Power Card / Place Presence(2) | 0.8 x 2 cardplay, 0.1 x Gain 9 Energy, 0.1 x 1 energy | 0.4 x Boon of Ancient Memories, 0.4 x Elemental Teachings, 0.3 x Study the Invaders' Fears, 0.3 x Share Secrets of Survival, 0.2 x Sleep and Never Waken |
| 3 | 4/8 Reclaim All / Place Presence(0); 2/8 Gain Power Card / Place Presence(2) | 0.6 x 2 cardplay, 0.2 x discard 2 elements for card play, 0.1 x SMoA on A7 | 0.9 x Elemental Teachings, 0.4 x Share Secrets of Survival, 0.4 x Study the Invaders' Fears, 0.1 x Haunted by Primal Memories, 0.1 x Pyroclastic Flow |

## Shroud of Silent Mist

12 seeds; the best opening beats the policy's own by +1.31 invader cards on average, clearly in 7 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 7/12 Gain Power Card / Place Presence(3,MountainOrWetland); 5/12 Place Presence(0) / Place Presence(0) | 0.8 x 2 cardplay, 0.5 x 1 energy, 0.1 x SoSM on A5 | 0.8 x Flowing and Silent Forms Dart By, 0.8 x The Fog Closes In, 0.1 x Rain of Blood, 0.1 x Here There Be Monsters, 0.1 x Unnerving Pall |
| 2 | 6/12 Place Presence(0) / Place Presence(0); 3/12 Gain Power Card / Place Presence(3,MountainOrWetland) | 0.4 x 1 energy, 0.2 x SoSM on A6, 0.2 x water energy | 0.8 x Dissolving Vapors, 0.2 x Flowing and Silent Forms Dart By, 0.2 x The Fog Closes In, 0.2 x Unnerving Pall, 0.1 x Entrancing Apparitions |
| 3 | 6/12 Reclaim All / Gain Power Card; 4/12 Place Presence(0) / Place Presence(0) | 0.2 x Moveonepresence.png, 0.2 x SoSM on A8, 0.2 x water energy | 0.6 x Flowing and Silent Forms Dart By, 0.3 x The Fog Closes In, 0.2 x Dissolving Vapors, 0.1 x Disorienting Landscape, 0.1 x Haunted by Primal Memories |

## Starlight Seeks Its Form

12 seeds; the best opening beats the policy's own by +1.28 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 4/6 Play 1 extra Card this turn / MovePresence(2); 1/6 Gain Power Card / Gain 1 Energy | 0.5 x Gain 1 Energy, 0.3 x MovePresence(3), 0.3 x Place Presence(0) | 0.7 x Peace of the Nighttime Sky, 0.3 x Shape the Self Anew, 0.3 x Call of the Dahan Ways, 0.2 x Unearth a Beast of Wrathful Stone, 0.2 x Favor of the Sun and Star-Lit Dark |
| 2 | 3/4 Play 1 extra Card this turn / MovePresence(2); 1/4 Gain Power Card / Gain 1 Energy | 1.0 x Place Presence(0), 0.5 x so1, 0.2 x Gain 1 Energy | 0.8 x Peace of the Nighttime Sky, 0.2 x Sunset's Fire Flows Across the Land, 0.2 x Mesmerized Tranquility, 0.2 x Twilight Fog Brings Madness, 0.2 x Gather the Scattered Light of Stars |
| 3 | 1/1 Play 1 extra Card this turn / MovePresence(2) | 1.0 x Reclaim(1), 1.0 x Reclaim(1/2) | 1.0 x Peace of the Nighttime Sky, 1.0 x Call to Trade |

## Stone's Unyielding Defiance

12 seeds; the best opening beats the policy's own by +4.24 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 9/12 Place Presence(2) / Gain 3 Energy; 3/12 Gain Power Card / Place Presence(1) | 1.0 x 3 energy | 0.7 x Plows Shatter on Rocky Ground, 0.2 x Jagged Shards Push From the Earth, 0.1 x Stubborn Solidity |
| 2 | 6/12 Reclaim All / Place Presence(3,MountainOrPresence) / Gain Elements(Earth,Earth); 4/12 Place Presence(2) / Gain 3 Energy | 0.9 x Energy+DrawMinor+CardPlay, 0.2 x earth | 0.4 x Plows Shatter on Rocky Ground, 0.4 x Stubborn Solidity, 0.2 x Indomitable Claim, 0.2 x Scarred and Stony Land, 0.2 x Jagged Shards Push From the Earth |
| 3 | 5/12 Place Presence(2) / Gain 3 Energy; 4/12 Gain Power Card / Place Presence(1) | 0.6 x 4 energy, 0.3 x earth, 0.1 x Energy+DrawMinor+CardPlay | 0.4 x Scarred and Stony Land, 0.3 x Plows Shatter on Rocky Ground, 0.2 x Stubborn Solidity, 0.1 x The Trees and Stones Speak of War, 0.1 x Indomitable Claim |

## Sun Bright Whirlwind

12 seeds; the best opening beats the policy's own by +2.19 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 8/12 Gain Power Card / Place Presence(4); 3/12 Place Presence(1) / Gain 4 Energy | 0.6 x 2 cardplay, 0.2 x 2 energy, 0.1 x SBW on A7 | 0.3 x Tempest of Leaves and Branches, 0.3 x Gift of Wind-Sped Steps, 0.3 x Gift of the Sunlit Air, 0.2 x Scatter to the Winds, 0.1 x Here There Be Monsters |
| 2 | 6/12 Gain Power Card / Place Presence(4); 6/12 Place Presence(1) / Gain 4 Energy | 0.5 x 3 cardplay, 0.2 x 2 cardplay, 0.1 x 2 energy | 0.5 x Tempest of Leaves and Branches, 0.3 x Gift of the Sunlit Air, 0.3 x Gift of Wind-Sped Steps, 0.3 x Scatter to the Winds, 0.2 x Favor of the Sun and Star-Lit Dark |
| 3 | 5/12 Reclaim All / Gain Power Card / Gain 1 Energy; 4/12 Place Presence(1) / Gain 4 Energy | 0.2 x air energy, 0.2 x 3 cardplay, 0.1 x SBW on A7 | 0.5 x Gift of Wind-Sped Steps, 0.4 x Tempest of Leaves and Branches, 0.4 x Gift of the Sunlit Air, 0.3 x Scatter to the Winds, 0.1 x Rouse the Trees and Stones |

## Thunderspeaker

16 seeds; the best opening beats the policy's own by +1.85 invader cards on average, clearly in 15 of 16.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 9/16 Place Presence(1) / Gain 4 Energy; 7/16 Place Presence(2,Dahan) / Place Presence(1,Dahan) | 0.6 x 2 cardplay, 0.4 x air energy, 0.4 x 2 energy | 0.8 x Sudden Ambush, 0.4 x Manifestation of Power and Glory, 0.2 x Voice of Thunder |
| 2 | 12/16 Place Presence(2,Dahan) / Place Presence(1,Dahan); 4/16 Place Presence(1) / Gain 4 Energy | 0.5 x air energy, 0.5 x 2 cardplay, 0.2 x fire energy | 0.9 x Words of Warning, 0.6 x Voice of Thunder, 0.3 x Manifestation of Power and Glory |
| 3 | 8/16 Place Presence(2,Dahan) / Place Presence(1,Dahan); 6/16 Reclaim All / Gain Power Card / Gain Power Card | 0.2 x 3 energy, 0.2 x sun energy, 0.2 x fire energy | 0.4 x Words of Warning, 0.4 x Manifestation of Power and Glory, 0.2 x Sudden Ambush, 0.1 x Voice of Thunder, 0.1 x Tigers Hunting |

## Towering Roots of the Jungle

12 seeds; the best opening beats the policy's own by +7.19 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 11/12 Gain Power Card / Place Presence(3) / Replace Presence with Incarna / Gain 1 Energy; 1/12 Gain Power Card / Place Presence(1) / Add Vitality to Incarna | 0.2 x 2 cardplay, 0.1 x TRotJ on A6, 0.1 x TRotJ on A5 |  |
| 2 | 11/12 Gain Power Card / Place Presence(3) / Replace Presence with Incarna / Gain 1 Energy; 1/12 Gain Power Card / Place Presence(1) / Add Vitality to Incarna | 0.3 x 2 cardplay, 0.2 x 2 energy | 0.8 x Radiant and Hallowed Grove, 0.5 x Blooming of the Rocks and Trees, 0.1 x Entwine the Fates of All |
| 3 | 5/12 Reclaim All / Place Presence(0); 4/12 Gain Power Card / Place Presence(1) / Add Vitality to Incarna | 0.4 x 2 energy, 0.2 x 2 cardplay, 0.1 x TRotJ on A8 | 0.6 x Blooming of the Rocks and Trees, 0.2 x Radiant and Hallowed Grove, 0.2 x Boon of Resilient Power, 0.1 x Entwine the Fates of All |

## Vengeance as a Burning Plague

12 seeds; the best opening beats the policy's own by +1.48 invader cards on average, clearly in 10 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 7/12 Gain Power Card / Add a Presence or Disease / Gain 1 Energy; 4/12 Place Presence(2,TownsOrCitiesOrBlight) / Place Presence(2,TownsOrCitiesOrBlight) | 0.3 x 2 energy, 0.3 x 2 cardplay, 0.1 x VaaBP on A2 | 0.6 x Plaguebearers, 0.4 x Fetid Breath Spreads Infection, 0.3 x Fiery Vengeance |
| 2 | 9/12 Place Presence(2,TownsOrCitiesOrBlight) / Place Presence(2,TownsOrCitiesOrBlight); 2/12 Gain Power Card / Add a Presence or Disease / Gain 1 Energy | 0.7 x 2 cardplay, 0.4 x 2 energy, 0.2 x fire energy | 0.5 x Fetid Breath Spreads Infection, 0.2 x Strike Low With Sudden Fevers, 0.2 x Haunted by Primal Memories, 0.1 x Entrap the Forces of Corruption, 0.1 x Rain of Blood |
| 3 | 8/12 Place Presence(2,TownsOrCitiesOrBlight) / Place Presence(2,TownsOrCitiesOrBlight); 2/12 Gain Power Card / Add a Presence or Disease / Gain 1 Energy | 0.5 x fire energy, 0.2 x animal energy, 0.2 x 2 energy | 0.7 x Strike Low With Sudden Fevers, 0.6 x Fiery Vengeance, 0.2 x Fetid Breath Spreads Infection, 0.2 x Plaguebearers, 0.1 x Favor of the Sun and Star-Lit Dark |

## Vital Strength of the Earth

12 seeds; the best opening beats the policy's own by +4.26 invader cards on average, clearly in 11 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 8/12 Reclaim All / Place Presence(2); 3/12 Gain 2 Energy / Place Presence(1) | 0.4 x 1 cardplay, 0.2 x 3 energy, 0.2 x VSotE on A6 | 0.5 x Draw of the Fruitful Earth, 0.2 x A Year of Perfect Stillness, 0.1 x Rituals of Destruction |
| 2 | 12/12 Gain 2 Energy / Place Presence(1) | 0.4 x 3 energy, 0.2 x 2 cardplay, 0.2 x 1 cardplay | 0.4 x Draw of the Fruitful Earth, 0.3 x Rituals of Destruction, 0.2 x Guard the Healing Land, 0.1 x Indomitable Claim, 0.1 x A Year of Perfect Stillness |
| 3 | 8/12 Gain 2 Energy / Place Presence(1); 4/12 Reclaim All / Place Presence(2) | 0.4 x 2 cardplay, 0.2 x 4 energy, 0.2 x 1 cardplay | 0.9 x Guard the Healing Land, 0.5 x A Year of Perfect Stillness, 0.2 x Draw of the Fruitful Earth |

## Volcano Looming High

12 seeds; the best opening beats the policy's own by +10.90 invader cards on average, clearly in 9 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 6/12 Place Presence(0,Mountain) / Place Presence(0,Mountain); 3/12 Reclaim All / Gain Power Card / Gain 3 Energy | 0.7 x 2 energy, 0.3 x VLH on A6, 0.2 x earth energy | 0.8 x Rain of Ash, 0.2 x Exaltation of Molten Stone, 0.1 x Pyroclastic Bombardment, 0.1 x Lava Flows |
| 2 | 8/12 Place Presence(0,Mountain) / Place Presence(0,Mountain); 2/12 Reclaim All / Gain Power Card / Gain 3 Energy | 0.5 x earth energy, 0.2 x 2 energy, 0.2 x fire | 0.4 x Pyroclastic Bombardment, 0.2 x Exaltation of Molten Stone, 0.2 x Lava Flows, 0.1 x Rain of Ash, 0.1 x Forests of Living Obsidian |
| 3 | 6/12 Gain Power Card / Place Presence(4,Mountain) / Play 1 extra Card this turn / Gain 2 Energy; 5/12 Place Presence(0,Mountain) / Place Presence(0,Mountain) | 0.2 x fire, 0.2 x earth, 0.2 x 2 cardplay | 0.2 x Pyroclastic Bombardment, 0.2 x Rain of Ash, 0.1 x The Trees and Stones Speak of War, 0.1 x Shadows of the Burning Forest, 0.1 x Exaltation of Molten Stone |

## Wandering Voice Keens Delirium

12 seeds; the best opening beats the policy's own by +9.68 invader cards on average, clearly in 12 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 6/12 Gain Power Card / Place Presence(2) / Gain 1 Energy / Gain Elements(Air); 6/12 Place Presence(3) / Place Presence(1) | 0.7 x 2 cardplay, 0.6 x 1 energy, 0.2 x WVKD- on A6 | 0.4 x Exhale Confusion and Delirium, 0.3 x Twist Perceptions, 0.2 x Turmoil's Touch, 0.2 x Frightful Keening |
| 2 | 6/12 Place Presence(3) / Place Presence(1); 4/12 Gain Power Card / Place Presence(2) / Gain 1 Energy / Gain Elements(Air) | 0.5 x 2 cardplay, 0.3 x 3 cardplay, 0.2 x Sun/Moon | 0.5 x Exhale Confusion and Delirium, 0.4 x Turmoil's Touch, 0.2 x Frightful Keening, 0.2 x Twist Perceptions, 0.1 x Sucking Ooze |
| 3 | 6/12 Place Presence(3) / Place Presence(1); 4/12 Reclaim All / Add or Move Incarna to Presence / Gain 1 Energy | 0.2 x 2 cardplay, 0.1 x WVKD- on A5, 0.1 x WVKD- on A3 | 0.5 x Exhale Confusion and Delirium, 0.4 x Twist Perceptions, 0.3 x Frightful Keening, 0.2 x Turmoil's Touch, 0.1 x Sleep and Never Waken |

## Wounded Waters Bleeding

12 seeds; the best opening beats the policy's own by +3.84 invader cards on average, clearly in 12 of 12.

| Round | Growth | Presence from | Cards played |
|---|---|---|---|
| 1 | 11/12 Gain Power Card / Place Presence(2); 1/12 Reclaim All / Gain Power Card / Gain 1 Energy | 0.9 x Water/Animal | 0.3 x Wrack with Pain and Grief, 0.2 x Draw to the Water's Edge, 0.1 x Shadows of the Burning Forest, 0.1 x Inflame the Fires of Life, 0.1 x Dry Wood Explodes in Smoldering Splinters |
| 2 | 9/12 Gain Power Card / Place Presence(2); 3/12 Reclaim All / Gain Power Card / Gain 1 Energy | 0.7 x GatherBlight, 0.1 x Water/Animal | 0.3 x Blood Water and Bloodlust, 0.2 x Wrack with Pain and Grief, 0.1 x Haunted by Primal Memories, 0.1 x Confounding Mists, 0.1 x Favor of the Sun and Star-Lit Dark |
| 3 | 11/12 Gain Power Card / Place Presence(2); 1/12 Reclaim All / Gain Power Card / Gain 1 Energy | 0.7 x 1 energy, 0.2 x GatherBlight, 0.1 x 3 energy | 0.6 x Wrack with Pain and Grief, 0.2 x Draw to the Water's Edge, 0.1 x Weep for What is Lost, 0.1 x Blood Water and Bloodlust, 0.1 x Favor of the Sun and Star-Lit Dark |


## Against the author's written strategies

Checked for the three spirits that have one (`strategies/`); 16 seeds each. Only partly agreeing.

- **River:** rounds 1 and 2 agree (growth 2, presence from the card-play track, 13/16 and 14/16). Round 3 differs: the search
  reclaims in 10/16 seeds where the author takes growth 2 again.
- **Lightning:** round 1 takes growth 3 (3 energy, presence from the card-play track) in 15/16, as in path 1. It differs from path 1
  in two ways: round 1 plays Raging Storm in about 80% of seeds (path 1 says never), and round 2 takes growth 3 again in 12/16
  where path 1 reclaims. Path 2 is not matched either (it starts with growth 2).
- **Thunderspeaker:** round 1 takes the written opening (presence plus 4 energy) in 9/16 seeds; 7/16 prefer the Dahan growth.
  Round 2 prefers the two-presence Dahan growth (12/16), as written.

## How to read the gain

"Gain" is the best searched line's score minus the rules player's own opening, in invader cards drawn. It ranges from +1.3 to +83
across spirits. Values above about 20 are spirits where the rules player's opening usually loses and the best line wins, and a win
counts as 100, so those numbers are not comparable to the small ones. In every spirit the best line is at least as good as the
policy's own opening (it is searched from it), so a gain alone says little; it does not show the table's openings are good.

## Spot-checks (no written strategy to compare with)

Judged only by whether the choices look sensible; the author should judge these.

- **Vital Strength:** round 1 reclaims and places 2 presence (8/12), rounds 2 and 3 mostly gain 2 energy plus 1 presence. Cards
  played are Draw of the Fruitful Earth, Guard the Healing Land, A Year of Perfect Stillness.
- **Eyes Watch from the Trees:** two presence each in rounds 1 and 2 (growth 2), then reclaim in round 3 (7/12).
- **Fathomless Mud of the Swamp:** one presence twice in rounds 1 and 2, reclaim in round 3 (10/12).
- **Stone's Unyielding Defiance:** round 1 takes 2 presence plus 3 energy (9/12), round 2 reclaims in 6/12.
