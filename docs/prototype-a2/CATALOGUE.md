# Prototype A2 · Buildings and equipment

[How to play](README.md) · [Playtest evidence](PLAYTEST.md)

## Reading the numbers

The table covers the Keep, 17 permanent shop buildings and 30 specializations. **Bold** entries are base sites. A row marked ↳ replaces its parent in place for the additional price shown. The footprint rotates in 90° steps along with its exit. The missing Archery Range corner is available for construction.

Costs are gold. Food is local demand for a troop site and local capacity for an economy site. Troop rows give time per regular recruit at full supply, followed by demand, unit HP, damage per attack, attack interval, reach and movement in tiles per second. Building HP is separate. Values assume no scars, equipment or support. The listed attack is the base hit before target-specific multipliers.

- Pikemen deal double damage to cavalry, including mounted archers. Light and heavy cavalry deal 70% extra to ranged and siege roles.
- Siege deals double damage to buildings. Rams and catapults attack structures. Ballistas can also target troops. Towers require sight, respect the neutral firing limit and deal 80% extra to siege. Tower specializations change damage, range, HP and cadence. Their names do not add unlisted effects.
- Stoneworks processes nearby terrain into an armor aura. Like the Smith and other support sites it uses a 2×3 footprint. It does not extract a resource. Its radius counts surrounding rock and mineral tiles, regardless of ownership.
- Support and food range use the shortest orthogonal distance between occupied cells. An adjacent neighbor touches an edge. Diagonal corners alone do not count. A family includes the base building and all its specializations.

## All 48 building entries

| Building | Tiles | Cost | HP | Production or effect |
|---|---|---:|---:|---|
| **Keep** | 4×4 | 0 | 1600 | Defend this. Losing it ends the battle. |
| **Barracks** | 3×3 | 28 | 220 | Guard / 3s · 4 food · 55 HP · 10 hit / 1s · 1 reach · 5.13 speed |
| ↳ Guardhouse | 3×3 | +21 | 240 | Guard / 2.65s · 4 food · 55 HP · 10 hit / 1s · 1 reach · 5.13 speed |
| ↳ Raider Camp | 3×3 | +21 | 200 | Raider / 2.45s · 4 food · 40 HP · 9 hit / 0.9s · 1 reach · 6.27 speed |
| ↳ Pikemen Camp | 3×3 | +21 | 230 | Pikeman / 3s · 4 food · 60 HP · 11 hit / 1.1s · 2 reach · 4.56 speed |
| **Archery Range** | 3×3 − 1 | 30 | 200 | Archer / 3.5s · 4 food · 35 HP · 8 hit / 1.2s · 6 reach · 4.79 speed |
| ↳ Crossbowmen | 3×3 − 1 | +21 | 210 | Crossbow / 3.6s · 4 food · 40 HP · 14 hit / 1.5s · 8 reach · 4.33 speed |
| ↳ Longbowmen | 3×3 − 1 | +21 | 190 | Longbow / 3.8s · 4 food · 32 HP · 10 hit / 1.3s · 9 reach · 4.56 speed |
| ↳ Skirmishers | 3×3 − 1 | +21 | 180 | Skirmisher / 2.35s · 4 food · 30 HP · 7 hit / 1s · 3 reach · 5.93 speed |
| **Stables** | 4×2 | 34 | 210 | Light Cav / 3.4s · 6 food · 66 HP · 11 hit / 1s · 1 reach · 7.41 speed |
| ↳ Heavy Cavalry | 4×2 | +21 | 230 | Heavy Cav / 3.7s · 6 food · 96 HP · 14 hit / 1.2s · 1 reach · 6.27 speed |
| ↳ Light Cavalry | 4×2 | +21 | 200 | Light Cav / 2.55s · 6 food · 66 HP · 11 hit / 1s · 1 reach · 7.41 speed |
| ↳ Mounted Archers | 4×2 | +21 | 190 | Horse Archer / 4s · 6 food · 38 HP · 8 hit / 1.1s · 6 reach · 6.84 speed |
| **Workshop** | 4×2 | 30 | 240 | Ram / 5s · 6 food · 182 HP · 25 hit / 2s · 1 reach · 3.65 speed |
| ↳ Catapult | 4×2 | +21 | 220 | Catapult / 7s · 6 food · 55 HP · 30 hit / 2.5s · 14 reach · 3.19 speed |
| ↳ Battering Ram | 4×2 | +21 | 260 | Ram / 3.9s · 6 food · 182 HP · 25 hit / 2s · 1 reach · 3.65 speed |
| ↳ Siege Ballista | 4×2 | +21 | 230 | Ballista / 7.5s · 6 food · 50 HP · 35 hit / 2.8s · 12 reach · 2.96 speed |
| **Tower** | 2×2 | 26 | 280 | 14 hit / 1.2s · 10 range |
| ↳ Archer Tower | 2×2 | +18 | 280 | 12 hit / 1s · 13 range |
| ↳ Cannon | 2×2 | +18 | 300 | 28 hit / 1.8s · 8 range |
| ↳ Mortar | 2×2 | +18 | 260 | 22 hit / 2.4s · 15 range |
| **Magic Tower** | 2×2 | 32 | 240 | 16 hit / 1.5s · 10 range |
| ↳ Frost Tower | 2×2 | +18 | 240 | 12 hit / 0.8s · 13 range |
| ↳ Flame Tower | 2×2 | +18 | 240 | 18 hit / 1s · 10 range |
| ↳ Lightning Tower | 2×2 | +18 | 240 | 42 hit / 2s · 10 range |
| **Wall** | 1×1 | 4 | 220 | Blocks movement. Friendly towers can fire through walls. |
| **Farm** | 2×2 | 14 | 140 | 6 food · 4 reach · 1g / 12s |
| ↳ Plantation | 2×2 | +15 | 150 | 9 food · 4 reach · 2g / 12s |
| ↳ Ranch | 2×2 | +15 | 150 | 8 food · 5 reach · 1g / 8s |
| ↳ Supply Depot | 2×2 | +15 | 180 | 6 food · 6 reach · 1g / 12s |
| **Market** | 2×2 | 22 | 130 | 2 food · 3 reach · 2g / 9s |
| ↳ Trading Post | 2×2 | +15 | 140 | 2 food · 4 reach · 3g / 8s |
| ↳ Treasury | 2×2 | +15 | 200 | 0 food · 0 reach · 4g / 9s |
| ↳ Merchant Guild | 2×2 | +15 | 140 | 2 food · 3 reach · 2g / 6s |
| **Smith** | 2×3 | 16 | 160 | Adjacent military +24 armor. |
| ↳ Armoury | 2×3 | +12 | 170 | Adjacent military +42 armor. |
| ↳ Weaponsmith | 2×3 | +12 | 170 | Adjacent military +20 armor and +20% hit. |
| ↳ Engineering Workshop | 2×3 | +12 | 170 | Adjacent military +20 armor and +20% wave rate. |
| **Drill yard** | 2×3 | 19 | 180 | Facing strip, 3 wide × 4 deep. Military +32% wave rate. |
| **Mill** | 2×3 | 14 | 200 | Radius 3. Farms +4 food. |
| ↳ Gristmill | 2×3 | +12 | 210 | Radius 3. Farms +7 food. |
| ↳ Windmill | 2×3 | +12 | 210 | Radius 5. Farms +4 food. |
| ↳ Roller mill | 2×3 | +12 | 210 | Radius 3. Farms +5 food and +50% gold rate. |
| **Infirmary** | 2×3 | 20 | 180 | Radius 3. Recruits heal 2 HP/s up to half HP. Cap 6 HP/s. |
| **Lookout** | 2×3 | 18 | 180 | Radius 3. Ranged troops and towers gain 2 range, capped at +4. Troops also gain acquisition. |
| **Stoneworks** | 2×3 | 14 | 180 | Radius 3. Military gains 6 armor per rock or mineral in the aura, up to 4 deposits. |
| **Toll house** | 2×3 | 16 | 180 | Radius 2. Economy gains 1 gold per pulse. Total bonus gold cap +4, including items. |
| **Signal post** | 2×3 | 21 | 180 | Radius 2. Each supplied military site queues one extra recruit at 12 and 24s, up to two per event. |

## All 35 items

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
| Fertilizer | Farm | 9 | +1 base food per fertile tile under this Farm, before soil bonuses. |
| Irrigation | Farm | 8 | +5 base food if water is within 2 tiles. |
| Industrial Furnace | Smith | 14 | Smith targets also gain +15% hit. |
| Local Bazaar | Economy | 11 | +1 gold per pulse for each different adjacent family. Maximum +3. |
| Efficient Rations | Military | 12 | Use 2 less food, minimum 1. |
| Caravan | Farm | 9 | Deliver food 3 tiles farther. Lose 1 base food. |
| Tax Office | Farm | 10 | Trade 2 base food for +2 gold every pulse. |
| Repeater | Tower | 11 | Tower fires twice as fast for 70% damage per shot. |
| Black Powder | Siege | 12 | Siege deals 75% more structure damage with 25% less HP. |
| Shock Lance | Cavalry | 13 | First direct unit hit deals triple damage. |

## Compatibility

**Military** covers every troop producer. **Duelist** requires units that attack other units. **Melee** and **Ranged** use the troop's attack type and exclude siege. **Cavalry** covers the Stables family, including mounted archers. **Siege** covers the Workshop family. **Tower** includes both physical and magic towers. **Economy** includes both Farm and Market families. **Smith** and **Farm** include their specializations. **Support** includes Smiths, Drill yards, Mills, Infirmaries, Lookouts, Stoneworks, Toll houses and Signal posts.

The Keep and Wall take no gear. All military sites and Farms have up to three slots. Smiths can combine Extended Reach and Industrial Furnace. Other support sites, Markets and towers currently have one compatible item type apiece. The level button stops when another slot would be unusable. Inventory copies are unique within each city. Any number of sites may use copies of a kind, one copy per site.

## Stacking and event order

1. **Find sources in local coordinates.** Each support building contributes once per target, even along a shared edge of several tiles. Different sources add together. Extended Reach changes the source area first. Equipment using terrain and neighbors then adds its own contributions. Shared Armory takes half the source's armor rounded down, at most 20, from a frozen pre-transfer total. Incoming shares cannot be passed onward.
2. **Apply limits.** Armor caps at 70. Reduction is armor divided by 100 plus armor, so 24 blocks about 19% and 70 blocks about 41%. Tower Shields multiply remaining ranged damage by 0.55. Additive power caps at +40%, production haste at +80%, bonus gold at +4 per pulse, Lookout reach at +4, Infirmary healing at 6 HP/s and Signal posts at two bonus units per event. Gear multipliers then multiply independently. Long Sight can add 3 beyond the Lookout cap.
3. **Allocate food.** Add Mill and item capacity changes before applying the terrain multiplier. Complete fertile coverage adds 50%. Orchard's Farm produces (6 + 4 − 1 − 2) × 1.5 = 10.5 food. Its normal 1 gold plus Tax Office and Toll house gives 4 per pulse. Caravan extends delivery range before routing. Efficient Rations reduces demand before priorities are applied.
4. **Produce at the actual door.** Rate combines supplied fraction, capped haste and any scar penalty. Elite Training multiplies the interval by 1.35 and War Drums by 2.5. Alarm Bell doubles the rate while the Keep is damaged. Conscription and Drums multiply wave size to six. Recruits file through the exit as it clears. A pending wave pauses the next cycle. Bonus units from Rapid Muster, Signal posts or Reserves never earn new waves or trigger more bonuses.
5. **Resolve combat.** New units take their stats and equipment from the site at spawn. Direct hits apply the relevant target multipliers, armor and shield. Poison refreshes a shared three-stack limit per target. It deals damage over time independently of armor. Blast and piercing damage can both reach the same secondary target, but neither creates other attacks, poison or healing. Vampiric Blade only uses health actually dealt on a direct hit. Phoenix Banner can revive a unit once.
6. **Recalculate after destruction.** Destroyed sites stop working. Future spawns use the recalculated support and food network. Troops already in the field retain their original stats. Last Stand affects only surviving troops of the destroyed producer once. At settlement equipment stays with the rebuilt building. Selling a building in planning returns every item to the bag.

The source of the building values is [ClashRules.cs](../../src/BackpackClash.Simulation/PrototypeA/ClashRules.cs) over the frozen configuration. [Equipment.cs](../../src/BackpackClash.Simulation/PrototypeA/Equipment.cs) defines item prices, compatibility and in-game descriptions. [Support.cs](../../src/BackpackClash.Simulation/PrototypeA/Support.cs) resolves spatial contributions and caps. The same simulation drives planning, combat, replays and offline trials.
