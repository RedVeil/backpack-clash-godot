# A6.2 catalogue

[How to play](README.md) · [Source values](../../src/BackpackClash.Simulation/CityDefense/Catalogue.cs)

Prices are in gold. Footprints rotate by 90°. L uses three plots in a 2 × 2 square. T uses four in a 3 × 2 rectangle.

## Army

| Building | Gold | Plots | Production | Base HP / damage |
|---|---:|---|---|---|
| Barracks | 9 | 2 × 2 | Two infantry every 5s | 36 / 8 |
| Archery Range | 10 | 3 × 1 | Two archers every 7s | 21 / 8 |
| Stables | 9 | L | One fast rider every 8s | 80 / 16 |
| War Camp | 10 | T | Four light infantry every 7s | 19 / 5 |
| Siege Workshop | 11 | 3 × 2 | One engine every 15s beside a Mine, triple damage to forts | 100 / 21 |

## Towers

These are the displayed hits with the 115% global multiplier, rounded to the nearest integer before armor. Base hits remain 5, 32, 15, 6, 9 and 13 in catalogue order. Poison and burn ticks keep their previous values.

| Building | Gold | Plots | Range | Attack |
|---|---:|---|---:|---|
| Watchtower | 6 | 1 | 3.3 | 6 damage every 0.6s |
| Cannon | 8 | 2 × 1 | 3.6 | 37 to the enemy with most HP every 2.3s |
| Mortar | 9 | L | 4.3 | 17 in a 1.2-tile cluster every 2.6s |
| Frost Tower | 6 | 1 | 3.15 | 7 and slow every 0.9s |
| Poison Tower | 7 | 2 × 1 | 3.9 | 10 and poison every 1s |
| Ballista | 9 | 3 × 1 | 4.8 | 15 to up to three in line every 1.6s |

## Economy and support

| Building | Gold | Plots | Effect |
|---|---:|---|---|
| Market | 8 | L | 3 gold every 6s |
| Farm | 6 | 2 × 1 | 5 food every 5s |
| Mine | 7 | 2 × 1 | 4 stone every 6s and activates adjacent Siege Workshops |
| Mill | 4 | 1 | Adjacent Farms produce 3 extra food |
| Workshop | 5 | 2 × 1 | Adjacent producers make 2 extra goods |
| War Drums | 5 | 1 | Adjacent recruitment takes 1s less |
| Blacksmith | 5 | 2 × 1 | Adjacent recruits gain 2 armor |
| Weapons Rack | 5 | 1 | Adjacent recruits deal 2 more damage |
| Training Ground | 5 | 2 × 1 | Recruits immediately ahead gain 12 HP and 2 damage |
| Bell | 4 | 1 | Adjacent towers fire 0.2s sooner |
| Banner | 4 | 1 | Adjacent recruits gain 10 HP |

## One slot per army building, tower or producer

| Worker or equipment | Gold | Fits | Effect |
|---|---:|---|---|
| Veteran | 4 | Army | +18 HP |
| Officer | 5 | Army | Recruit 1s sooner |
| Engineer | 4 | Tower | +1.5 range |
| Merchant | 4 | Producer | +3 goods per cycle |
| Poison Flask | 4 | Army or tower | Poison for 4 damage per second for 3s |
| Fire Arrows | 4 | Archery Range, Siege Workshop or tower | Burn for 6 damage per second for 2s |
| Ice Crystal | 3 | Army or tower | Halve movement for 2s |
| Heavy Armor | 4 | Army | +3 armor |

Armor reduces each direct hit to a minimum of 1 damage. Repeated applications of the same status refresh its duration. Poison and burn affect troops. Support buildings have no slots.
