# A3 field guide

[Play A3](README.md) · [Trial report](PLAYTEST.md) · [Catalogue source](../../src/BackpackClash.Simulation/PrototypeA/ArmyCatalogue.cs)

## Commanders

Choose once at setup. The benefits and drawbacks below apply to the whole match. The tables that follow give prices before the commander's adjustments.

| Race | Commander | Advantage | Cost |
|---|---|---|---|
| Humans | Marshal | +9% rate per other troop family within 2 (max 2). Royal Guard holds the line. | Military branches cost +5g. |
| Humans | Merchant Prince | Houses give Markets +2 gold. Economy branches cost 5g less. Guild Halls earn 4g per 8s. | New military sites cost +6g. |
| Humans | Castellan | Walls and towers have +35% HP. Each within 2 gives troops +14 armor (max 3). Unlocks Bastion. | Stables cost +12g. |
| Orks | Beastmaster | All troops move 20% faster. Boars hit 12% harder and recruit 16% faster near Hunters (3). Unlocks Tuskgard. | All recruitment rates ×0.84. |
| Orks | Iron Warlord | Recruits wear +10 armor. Unlocks Ironclads, Iron Boars and Smiths. | New military sites cost +5g. Recruitment ×0.85. |
| Orks | Horde Lord | War Huts cost 6g less and recruit 30% faster. Unlocks three-body Warbands. | Troops lose 16% HP. Military III costs +10g. |
| Dwarves | Forge King | Foundries add 12 more armor. Military III costs 12g less. Unlocks Kingsguard. | New military sites cost +6g. |
| Dwarves | Master Engineer | Engineering recruits 20% faster, another +25% rate near a Foundry (3). Unlocks Steam Tank. | Clan Hall recruitment ×0.8. |
| Dwarves | Mountain Lord | Mines earn +1g near deposits. Defenses gain 30% HP near deposits (2). Unlocks Mountain Fort. | Mobile recruitment ×0.9. |

## Reading the trees

Each side has a locked 4×4 Keep with 1,600 HP. Bold entries are level I. Indented entries replace their parent for the additional price shown. A commander in parentheses is required. Branches keep the footprint and door at every rotation. The missing corner on an eight-cell site stays available. A level II choice is permanent after commitment. Each branch has exactly one level III advancement, retaining the building, unit identity and role.

| Family | III price | Change from II |
|---|---:|---|
| Troop sites | 32g | HP ×1.30, damage ×1.22, recruitment rate ×1.10. Forge King pays 20g, Horde Lord pays 42g. |
| Towers | 25g | Damage ×1.30, rate ×1.15 |
| Economy | 22g | Pulse rate ×1.20 and +2 base food where capacity is positive |
| Smith and Mill | 17g | +1 radius. Existing positive armor and power bonuses gain 10 points each, haste gains 10 points and positive food gains 2. |
| War Drums | 17g | +1 radius. Marching Band gives 40% haste or Rage Totem gives 32% power. |
| Foundry | 17g | +1 radius, +10 percentage points of haste |

A compatible level I or II site has one slot. Level III opens the second. Unbranched utilities stay at I. The Keep and all walls have no slots. New sites refund 100% of construction and upgrades, committed sites refund 60% rounded down. Land, clearing and relocation costs stay spent. Undo restores one planning action, including the previous item ledger.

Military rows show wave size and interval, demand, then unit health, attack damage and interval, range and movement in tiles per second. Economic rows show local food capacity, reach and income. Source ranges use shortest occupied-cell Manhattan distance. An adjacent building shares a tile edge.

- Pikes, Boar Hooks and Shieldbearers deal double to mounted troops. Mounted melee gains 70% against ranged and siege **roles**. Mounted archers count as cavalry and ranged.
- Hammerers, Brutes and Marksmen hit heavy units or units with at least 25 armor for 1.65×. Heavy Cavalry, Royal Guard, Ironclads, Iron Boars, Tuskgard, Shieldbearers, Kingsguard, Steam Tanks, Rams and Crushers start with 15 armor.
- Siege deals double damage to buildings. A dual-target weapon can also attack units. Loot orders prefer economic targets. Towers use line of sight, can shoot through friendly walls and deal 80% extra against siege.
- All race mechanics use the same local coordinates, including when a city appears on the right. Every map has the same 9×9 opening court, six seeded outer sectors, a 2×2 fertile patch, two forest and two mineral tiles inside the court. Outer deposits and tree cover vary by seed.

## Humans

Fertile coverage increases Farm output linearly to +50% after flat changes. Houses do not stack. A second House can cover new sites or free the first for relocation.

| Building | Cells | Gold | Site HP | Output or effect |
|---|---|---:|---:|---|
| **Farm** | 2×2 | 14 | 140 | 6 food · reach 4 · 1g / 12s |
| ↳ Plantation | 2×2 | +15 | 150 | 9 food · reach 4 · 2g / 12s |
| ↳ Ranch | 2×2 | +15 | 150 | 8 food · reach 5 · 1g / 8s |
| ↳ Supply Depot | 2×2 | +15 | 180 | 6 food · reach 6 · 1g / 12s |
| **Market** | 2×2 | 22 | 130 | 2 food · reach 3 · 2g / 9s |
| ↳ Trading Post | 2×2 | +15 | 140 | 2 food · reach 4 · 3g / 8s |
| ↳ Treasury | 2×2 | +15 | 200 | 0 food · reach 0 · 4g / 9s |
| ↳ Merchant Guild | 2×2 | +15 | 140 | 2 food · reach 3 · 2g / 6s |
| ↳ Guild Hall (Merchant Prince) | 2×2 | +19 | 160 | 3 food · reach 4 · 4g / 8s |
| **House** | 2×2 | 13 | 135 | Radius 2. +2 farm food, +1 Market gold, +10% military rate. One House per target. |
| **Barracks** | 3×3 | 28 | 220 | 1 × Guard / 3s · 4 food · 55 HP · 10 / 1s · reach 1 · speed 5.13 |
| ↳ Guardhouse | 3×3 | +21 | 240 | 1 × Guard / 2.65s · 4 food · 55 HP · 10 / 1s · reach 1 · speed 5.13 |
| ↳ Raider Camp | 3×3 | +21 | 200 | 1 × Raider / 2.45s · 4 food · 40 HP · 9 / 0.9s · reach 1 · speed 6.27 · loot |
| ↳ Pikemen Camp | 3×3 | +21 | 230 | 1 × Pikeman / 3s · 4 food · 60 HP · 11 / 1.1s · reach 2 · speed 4.56 |
| ↳ Royal Guard (Marshal) | 3×3 | +24 | 235 | 1 × Royal Guard / 3.55s · 5 food · 90 HP · 12 / 1.1s · reach 1 · speed 4.4 |
| **Archery Range** | 3×3 − 1 | 30 | 200 | 1 × Archer / 3.5s · 4 food · 35 HP · 8 / 1.2s · reach 6 · speed 4.79 |
| ↳ Crossbowmen | 3×3 − 1 | +21 | 210 | 1 × Crossbow / 3.6s · 4 food · 40 HP · 14 / 1.5s · reach 8 · speed 4.33 |
| ↳ Longbowmen | 3×3 − 1 | +21 | 190 | 1 × Longbow / 3.8s · 4 food · 32 HP · 10 / 1.3s · reach 9 · speed 4.56 |
| ↳ Skirmishers | 3×3 − 1 | +21 | 180 | 1 × Skirmisher / 2.35s · 3 food · 30 HP · 7 / 1s · reach 3 · speed 5.93 · loot |
| **Stables** | 4×2 | 34 | 210 | 1 × Light Cav / 3.4s · 6 food · 66 HP · 11 / 1s · reach 1 · speed 7.41 |
| ↳ Heavy Cavalry | 4×2 | +21 | 230 | 1 × Heavy Cav / 3.7s · 7 food · 96 HP · 14 / 1.2s · reach 1 · speed 6.27 |
| ↳ Light Cavalry | 4×2 | +21 | 200 | 1 × Light Cav / 2.55s · 6 food · 66 HP · 11 / 1s · reach 1 · speed 7.41 |
| ↳ Mounted Archers | 4×2 | +21 | 190 | 1 × Horse Archer / 4s · 6 food · 38 HP · 8 / 1.1s · reach 6 · speed 6.84 |
| **Workshop** | 4×2 | 30 | 240 | 1 × Ram / 5s · 6 food · 182 HP · 25 / 2s · reach 1 · speed 3.65 · buildings |
| ↳ Catapult | 4×2 | +21 | 220 | 1 × Catapult / 7s · 6 food · 55 HP · 30 / 2.5s · reach 14 · speed 3.19 · buildings |
| ↳ Battering Ram | 4×2 | +21 | 260 | 1 × Ram / 3.9s · 6 food · 182 HP · 25 / 2s · reach 1 · speed 3.65 · buildings |
| ↳ Siege Ballista | 4×2 | +21 | 230 | 1 × Ballista / 7.5s · 6 food · 50 HP · 35 / 2.8s · reach 12 · speed 2.96 · dual |
| **Smith** | 2×3 | 16 | 160 | +24 armor to adjacent military. |
| ↳ Armoury | 2×3 | +12 | 170 | +42 armor to adjacent military. |
| ↳ Weaponsmith | 2×3 | +12 | 170 | +20 armor and +20% hit to adjacent military. |
| ↳ Engineering Workshop | 2×3 | +12 | 170 | +20 armor and +20% rate to adjacent military. |
| **Drill yard** | 2×3 | 19 | 180 | Military +32% rate on the 3-wide, 4-deep facing strip. |
| **Mill** | 2×3 | 14 | 200 | Farms +4 food within 3. |
| ↳ Gristmill | 2×3 | +12 | 210 | Farms +7 food within 3. |
| ↳ Windmill | 2×3 | +12 | 210 | Farms +4 food within 5. |
| ↳ Roller mill | 2×3 | +12 | 210 | Farms +5 food and +50% rate within 3. |
| **Infirmary** | 2×3 | 20 | 180 | Radius 3. Heal 2 HP/s up to half HP. |
| **Signal post** | 2×3 | 21 | 180 | Radius 2. One extra recruit at 12 and 24s when supplied. |
| **Lookout** | 2×3 | 18 | 180 | Radius 3. Ranged troops and towers gain 2 range. Troops also gain acquisition. |
| **Stoneworks** | 2×3 | 14 | 180 | Radius 3. +6 armor per rock or mineral tile, including unowned deposits. Max 4 tiles. |
| **Toll house** | 2×3 | 16 | 180 | Radius 2. Economy gains 1 gold per pulse. |
| **Tower** | 2×2 | 26 | 280 | 14 damage / 1.2s · range 10 |
| ↳ Archer Tower | 2×2 | +18 | 280 | 12 damage / 1s · range 13 |
| ↳ Cannon | 2×2 | +18 | 300 | 28 damage / 1.8s · range 8 |
| ↳ Mortar | 2×2 | +18 | 260 | 22 damage / 2.4s · range 15 |
| ↳ Bastion (Castellan) | 2×2 | +22 | 445 | 22 damage / 1.15s · range 12 |
| **Magic Tower** | 2×2 | 32 | 240 | 16 damage / 1.5s · range 10 |
| ↳ Frost Tower | 2×2 | +18 | 240 | 12 damage / 0.8s · range 13 |
| ↳ Flame Tower | 2×2 | +18 | 240 | 18 damage / 1s · range 10 |
| ↳ Lightning Tower | 2×2 | +18 | 240 | 42 damage / 2s · range 10 |
| **Wall** | 1×1 | 4 | 220 | Obstacle. |

## Orks

Each Hunter Camp counts owned, unoccupied grass and fertile tiles within 3 as one point and forest as six. Divide each tile between all camps in range, sum, then floor one food per six points, capped at six extra food per camp. Water, rock, mineral, neutral and locked tiles give nothing. Clearing and occupancy update this immediately. Only the Iron Warlord can build the Smith family here.

| Building | Cells | Gold | Site HP | Output or effect |
|---|---|---:|---:|---|
| **Hunter Camp** | 2×2 | 13 | 160 | 5 food · reach 4 · 1g / 14s |
| ↳ Trappers | 2×2 | +15 | 160 | 8 food · reach 4 · 1g / 11s |
| ↳ Trail Runners | 2×2 | +15 | 160 | 6 food · reach 7 · 1g / 14s |
| **Scrap Market** | 2×2 | 18 | 160 | 1 food · reach 3 · 2g / 11s |
| ↳ Salvagers | 2×2 | +15 | 160 | 1 food · reach 3 · 3g / 9s |
| ↳ Camp Kitchen | 2×2 | +14 | 160 | 5 food · reach 5 · 2g / 12s |
| **War Hut** | 3×3 | 24 | 235 | 1 × Ork Boy / 2.55s · 4 food · 43 HP · 10 / 0.95s · reach 1 · speed 5.5 |
| ↳ Raiders | 3×3 | +17 | 235 | 1 × Raider / 2.25s · 4 food · 38 HP · 10 / 0.8s · reach 1 · speed 6.6 · loot |
| ↳ Brutes | 3×3 | +22 | 235 | 1 × Brute / 3.2s · 5 food · 75 HP · 16 / 1.25s · reach 1 · speed 4.6 |
| ↳ Mob | 3×3 | +17 | 235 | 2 × Scrapper / 3.2s · 5 food · 31 HP · 7 / 0.9s · reach 1 · speed 5.8 |
| ↳ Warband (Horde Lord) | 3×3 | +19 | 235 | 3 × Swarm Boy / 4.45s · 6 food · 29 HP · 7 / 0.85s · reach 1 · speed 5.7 |
| ↳ Ironclads (Iron Warlord) | 3×3 | +23 | 235 | 1 × Ironclad / 3.8s · 6 food · 86 HP · 14 / 1.1s · reach 1 · speed 4.5 |
| **Beast Pens** | 4×2 | 29 | 235 | 1 × Boar Rider / 3s · 5 food · 55 HP · 11 / 1s · reach 1 · speed 7.6 |
| ↳ Wild Riders | 4×2 | +19 | 235 | 1 × Wild Rider / 2.55s · 5 food · 47 HP · 10 / 0.85s · reach 1 · speed 8.5 |
| ↳ Spear Riders | 4×2 | +20 | 235 | 1 × Spear Rider / 3.5s · 5 food · 42 HP · 10 / 1s · reach 4 · speed 7.2 |
| ↳ Tuskgard (Beastmaster) | 4×2 | +24 | 235 | 1 × Tuskgard / 3.95s · 6 food · 76 HP · 13 / 1.1s · reach 1 · speed 7.6 |
| ↳ Iron Boars (Iron Warlord) | 4×2 | +24 | 235 | 1 × Iron Boar / 4.2s · 6 food · 95 HP · 15 / 1.15s · reach 1 · speed 6.3 |
| **Thrower Camp** | 3×3 − 1 | 25 | 205 | 1 × Thrower / 2.9s · 4 food · 33 HP · 8 / 1s · reach 4 · speed 5.4 |
| ↳ Boar Hooks | 3×3 − 1 | +18 | 205 | 1 × Hook Hunter / 2.9s · 4 food · 51 HP · 12 / 1s · reach 2 · speed 5 |
| ↳ Slingers | 3×3 − 1 | +18 | 205 | 1 × Slinger / 2.75s · 4 food · 28 HP · 7 / 0.85s · reach 6 · speed 5.8 |
| **Siege Yard** | 4×2 | 28 | 235 | 1 × Log Ram / 4.7s · 5 food · 149 HP · 23 / 1.8s · reach 1 · speed 4 · buildings |
| ↳ Skull Crusher | 4×2 | +21 | 235 | 1 × Crusher / 4.9s · 6 food · 205 HP · 30 / 2s · reach 1 · speed 3.8 · buildings |
| ↳ Rock Lobber | 4×2 | +21 | 235 | 1 × Lobber / 6s · 5 food · 56 HP · 24 / 2.1s · reach 10 · speed 3.7 · dual |
| **War Drums** | 2×3 | 17 | 140 | Military +20% rate within 2. |
| ↳ Marching Band | 2×3 | +13 | 170 | Military +30% rate within 2. |
| ↳ Rage Totem | 2×3 | +13 | 170 | Military +22% hit within 2. |
| **Shaman Hut** | 2×3 | 19 | 145 | Radius 3. Heal 2 HP/s to half HP. One bonus recruit at 12 and 24s if supplied. |
| **Fighting Pit** | 2×3 | 15 | 155 | Within 2, +8% hit per military site present, max 24%. |
| **Smith** | 2×3 | 16 | 160 | +24 armor to adjacent military. |
| ↳ Armoury | 2×3 | +12 | 170 | +42 armor to adjacent military. |
| ↳ Weaponsmith | 2×3 | +12 | 170 | +20 armor and +20% hit to adjacent military. |
| ↳ Engineering Workshop | 2×3 | +12 | 170 | +20 armor and +20% rate to adjacent military. |
| **Watchtower** | 2×2 | 20 | 190 | 10 damage / 1.2s · range 8 |
| ↳ Spike Tower | 2×2 | +15 | 240 | 22 damage / 1.4s · range 6 |
| ↳ Sentry | 2×2 | +15 | 185 | 10 damage / 1s · range 11 |
| **Barricade** | 1×1 | 3 | 135 | Light obstacle. |

## Dwarves

A Mine may occupy owned rock. It earns one extra gold per two owned rock or mineral tiles within 2, including its footprint, rounding up to a maximum of three. A Foundry within 2 of at least one Mine gives another 10 armor and 12% rate. Mushroom Farms gain 2 food per nearby industrial family (Mine and Foundry within 2, maximum four). The Engineer Guild and Master Engineer bonuses are independent.

| Building | Cells | Gold | Site HP | Output or effect |
|---|---|---:|---:|---|
| **Mushroom Farm** | 2×2 | 17 | 160 | 7 food · reach 4 · 1g / 13s |
| ↳ Deep Cellar | 2×2 | +18 | 160 | 11 food · reach 4 · 1g / 12s |
| ↳ Tunnel Network | 2×2 | +18 | 160 | 8 food · reach 7 · 1g / 10s |
| **Mine** | 2×2 | 23 | 160 | 0 food · reach 0 · 1g / 11s |
| ↳ Deep Shaft | 2×2 | +17 | 160 | 0 food · reach 0 · 3g / 10s |
| ↳ Mine Canteen | 2×2 | +17 | 160 | 4 food · reach 4 · 2g / 11s |
| **Clan Hall** | 3×3 | 33 | 235 | 1 × Clansman / 3.7s · 5 food · 76 HP · 13 / 1.1s · reach 1 · speed 4.1 |
| ↳ Axeguards | 3×3 | +22 | 235 | 1 × Axeguard / 3.6s · 5 food · 76 HP · 16 / 0.95s · reach 1 · speed 4.4 |
| ↳ Shieldbearers | 3×3 | +21 | 235 | 1 × Shieldbearer / 3.95s · 6 food · 102 HP · 10 / 1.25s · reach 2 · speed 3.7 |
| ↳ Hammerers | 3×3 | +22 | 235 | 1 × Hammerer / 3.85s · 5 food · 82 HP · 20 / 1.3s · reach 1 · speed 4 |
| ↳ Kingsguard (Forge King) | 3×3 | +25 | 235 | 1 × Kingsguard / 4.45s · 7 food · 117 HP · 16 / 1.2s · reach 1 · speed 3.9 |
| **Rifle Range** | 3×3 − 1 | 35 | 205 | 1 × Rifleman / 4s · 5 food · 48 HP · 15 / 1.45s · reach 8 · speed 4 |
| ↳ Marksmen | 3×3 − 1 | +22 | 205 | 1 × Marksman / 4.5s · 5 food · 42 HP · 22 / 1.8s · reach 10 · speed 3.8 |
| ↳ Scatterguns | 3×3 − 1 | +21 | 205 | 1 × Gunner / 3.6s · 5 food · 57 HP · 10 / 0.85s · reach 5 · speed 4 |
| **Engineering** | 4×2 | 37 | 235 | 1 × Field Gun / 6.1s · 6 food · 76 HP · 30 / 2.4s · reach 11 · speed 3 · dual |
| ↳ Siege Battery | 4×2 | +23 | 235 | 1 × Bombard / 6.9s · 7 food · 84 HP · 44 / 2.5s · reach 15 · speed 2.9 · buildings |
| ↳ Organ Guns | 4×2 | +23 | 235 | 1 × Organ Gun / 5.8s · 6 food · 73 HP · 17 / 1.3s · reach 9 · speed 3.2 · dual |
| ↳ Steam Tanks (Master Engineer) | 4×2 | +27 | 235 | 1 × Steam Tank / 6.7s · 7 food · 161 HP · 23 / 1.75s · reach 5 · speed 3.7 · dual |
| **Foundry** | 2×3 | 19 | 210 | Radius 3. Military +15 armor before district effects. |
| ↳ Blast Furnace | 2×3 | +15 | 230 | As Foundry and +18% rate. |
| ↳ Steelworks | 2×3 | +15 | 230 | As Foundry with 28 base armor. |
| **Smith** | 2×3 | 16 | 160 | +24 armor to adjacent military. |
| ↳ Armoury | 2×3 | +12 | 170 | +42 armor to adjacent military. |
| ↳ Weaponsmith | 2×3 | +12 | 170 | +20 armor and +20% hit to adjacent military. |
| ↳ Engineering Workshop | 2×3 | +12 | 170 | +20 armor and +20% rate to adjacent military. |
| **Stoneworks** | 2×3 | 14 | 180 | Radius 3. +6 armor per rock or mineral tile, including unowned deposits. Max 4 tiles. |
| **Lookout** | 2×3 | 18 | 180 | Radius 3. Ranged troops and towers gain 2 range. Troops also gain acquisition. |
| **Engineer Guild** | 2×3 | 18 | 195 | Radius 2. Level II troops +15% hit, III +25%. |
| **Guard Tower** | 2×2 | 29 | 345 | 15 damage / 1.15s · range 11 |
| ↳ Sharpshooters | 2×2 | +20 | 315 | 24 damage / 1.6s · range 14 |
| ↳ Garrison | 2×2 | +20 | 410 | 12 damage / 0.7s · range 9 |
| ↳ Mountain Fort (Mountain Lord) | 2×2 | +24 | 505 | 25 damage / 1.4s · range 13 |
| **Cannon Tower** | 2×2 | 35 | 330 | 32 damage / 2s · range 12 |
| ↳ Howitzer | 2×2 | +21 | 325 | 38 damage / 2.1s · range 16 |
| ↳ Rotary Cannon | 2×2 | +21 | 350 | 16 damage / 0.85s · range 10 |
| **Reinforced Wall** | 1×1 | 6 | 340 | Reinforced obstacle. |

## Shared equipment

Five paid offers and three choices for one free pick per round. Rerolls cost 5g and leave the free choices intact. Pin an offer to keep it. The seed, round, roll index, pins, roster and current city determine the selection. Gifts and the first four paid positions prefer usable items. The last can suggest another strategy. No item requires an online unlock.

**Military** means any troop site. **Duelist** requires the ability to fight units. **Melee** and **Ranged** use the deployed attack type, excluding siege. **Siege** and **Cavalry** use unit role and mount. **Farm** includes Human Farms, Hunter Camps and Mushroom Farms. **Economy** includes all pulsing gold sites. **Smith** also includes Foundries. **Support** includes all support sites and Houses. **Tower** includes every firing defense. Each family includes its branches. An incompatible item returns to the bag when the branch changes. A swap exchanges both items if legal, otherwise the displaced one goes to the bag. No two copies of a kind on one site.

| Item | Fits | Gold | Effect |
|---|---|---:|---|
| Heavy Plating | Military | 13 | +32 armor. Move 20% slower. |
| Berserker Axe | Melee | 12 | Attack 65% faster below half HP. |
| Poisoned Steel | Duelist | 15 | Unit hits add 2 poison DPS for 3s. Up to 3 stacks. Hits refresh duration. |
| Blast Arrows | Ranged | 17 | Unit hits splash 40% damage to other foes within 1.5 tiles. |
| Vampiric Blade | Melee | 14 | While alive, heal 30% of direct unit damage. No overkill healing. |
| Tower Shields | Military | 12 | Take 45% less ranged and tower damage after armor. |
| Phoenix Banner | Military | 18 | Revive once at 35% HP and clear poison. Lose 10% attack damage. |
| Piercing Bolts | Ranged | 15 | Unit hits also strike one foe behind the target within 3 tiles for 70%. |
| Breach Hammer | Melee | 10 | Deal 80% more damage to structures, 10% less to troops. |
| Long Sight | Ranged | 14 | Gain 3 reach and acquisition. Attack interval is 20% longer. |
| Courier Boots | Military | 9 | Move 45% faster with 10% less HP. |
| Conscription | Military | 17 | Two recruits per wave. Each has 65% HP and deals 65% damage. |
| Elite Training | Military | 16 | 60% more HP and 40% more damage. Waves take 35% longer. |
| War Drums | Military | 13 | Triple the wave size. Gather for 2.5 times as long per wave. |
| Rapid Muster | Military | 11 | Send two extra recruits at battle start if supplied. |
| Reserves | Military | 14 | One extra recruit every third regular wave. |
| Alarm Bell | Military | 8 | Double production rate while your Keep is damaged. |
| Last Stand | Military | 10 | When this site falls, its living troops heal 35% max HP and gain 50% damage. |
| Shared Armory | Military | 12 | Give adjacent military sites half your pre-share armor, up to 20 each. |
| Forest Training | Military | 10 | +6% hit per forest tile touching an edge. Maximum +30%. |
| Military District | Military | 12 | +12% rate per adjacent military site. Maximum +36%. |
| Lone Watch | Military | 13 | +30% hit and +20 armor with no adjacent buildings. |
| Extended Reach | Support | 14 | Project support two tiles farther. Drill strips extend forward. |
| Cross Training | Military | 13 | +12% hit per different adjacent military family other than your own. |
| Rear Guard | Military | 10 | +2 armor per tile from your front edge. Maximum +32. |
| Fertilizer | Farm | 9 | +1 base food per fertile tile under this food site, before soil bonuses. |
| Irrigation | Farm | 8 | +5 base food if water is within 2 tiles. |
| Industrial Furnace | Smith | 14 | Smith or Foundry targets also gain +15% hit. |
| Local Bazaar | Economy | 11 | +1 gold per pulse for each different adjacent family. Maximum +3. |
| Efficient Rations | Military | 12 | Use 2 less food, minimum 1. |
| Caravan | Farm | 9 | Deliver food 3 tiles farther. Lose 1 base food. |
| Tax Office | Farm | 10 | Trade 2 base food for +2 gold every pulse. |
| Repeater | Tower | 11 | Tower fires twice as fast for 70% damage per shot. |
| Black Powder | Siege | 12 | Siege deals 75% more structure damage with 25% less HP. |
| Shock Lance | Cavalry | 13 | First direct unit hit deals triple damage. |
| Recruitment Office | Military | 12 | +10% rate per adjacent economic site, up to 30%. |
| Field Kitchen | Economy | 14 | Adjacent troop sites use 1 less food. Max 2 from kitchens. |
| Master Plans | Military | 13 | +10 armor per building level. At III also gain +15% hit. |
| Overtime | Farm | 11 | +65% gold rate. Lose 3 base food. |
| Rider Spurs | Cavalry | 12 | +25% speed. +12% hit per adjacent food site, up to two. |
| Survey Lens | Tower | 12 | +4 tower range. Fire at 85% rate. |
| Marching Orders | Support | 10 | Adjacent troops move 20% faster. Maximum +40% from orders. |
| Frontier Pay | Military | 11 | +4% hit per acquired sector up to +24%. |

## Modifier order and caps

1. Use the base definition and selected branch. Set batch size, food demand, costs and the level III multipliers above. Apply commander factors, including rounded fortification HP. A personal recruitment multiplier sits outside the haste cap.
2. Resolve local sources once per source and target. Extended Reach and the III support radius extend the projected area. The industrial, wilderness and formation checks use raw site families, terrain and occupation. No source feeds its own output back as input.
3. Add spatial and equipment modifiers. Armor caps at 70, additive haste at 80%, power at 40%, extra gold at 4 per pulse, extra reach at 4, healing at 6 HP/s, bonus recruits at two per event, kitchen relief at two and Marching Orders at 40%. Shared Armory transfers from a frozen pre-transfer total. Long Sight can add 3 beyond the reach cap.
4. Clamp base food at zero before the Human fertility multiplier. Reduce demand to at least one. Allocate within delivery range by priority, balancing the supplied fraction within each tier. Multiply personal rate by (1 + haste / 100), equipment rate factors, supply fraction and 0.85 for a scar. Production time is the base interval divided by that rate. Zero supply stops production. Discrete ticks and congested exits can delay actual deployment.
5. Equipment multipliers combine independently. Conscription and War Drums can multiply a three-body Warband to 18. The queue drains through one exit before another regular charge. Extra recruits cannot create new waves. Alarm Bell doubles rate during Keep damage.
6. Apply target multipliers, then armor reduction of armor / (100 + armor), then ranged shields. Secondary damage never chains. Poison bypasses armor and refreshes the duration. Phoenix clears poison, Vampiric Blade heals only direct damage dealt. Last Stand affects surviving troops of the fallen site once.
7. Rebuild food and support after a destruction batch. Deployed units keep their original stats and equipment. Rebuilt sites retain their items and levels on settlement.

[Spatial effects](../../src/BackpackClash.Simulation/PrototypeA/Districts.cs) · [Equipment](../../src/BackpackClash.Simulation/PrototypeA/Equipment.cs) · [Combat](../../src/BackpackClash.Simulation/SandCombat/BattleSession.cs)
