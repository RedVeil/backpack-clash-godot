# Design and rules

A city determines what can be fielded. The deployment map determines where those capabilities fight. Opponents cannot attack the inventory. No path, output, terrain, Keep, repair or paid specialization checks from the older modes apply.

## Inventory and acquisition

Each kingdom starts with 110g of total nominal value. The kit is charged at list price before commander adjustments. Humans have Barracks, Farm, House and Watchtower. Orks have War Hut, Hunting Lodge, War Drums and Watchtower. Dwarves have Clan Hall, Mushroom Farm, Blacksmith and Watchtower. This leaves 56g, 54g and 54g respectively.

Only unlocked cells in the starting 5×5 area and its extensions are playable. Merchant removes the last four cells in the bottom row. A clockwise turn normalizes the enclosing rectangle, so holes can remain free or contain another site. An expansion must share a side, contain no occupied or unlocked cell, and can project in any direction. Each offer draws three distinct shapes of four or five cells. There is no outer map limit. Every shape has a legal position by aligning its leftmost cell one step east of a rightmost inventory cell. Deferred opportunities queue in order.

Each round includes eight paid offers and one pick among four gifts. All players draw from the same five pools. Open slots prioritize missing army, economy, defense, support and gear categories in that order. Additional paid slots and the remaining three gifts use weights 3/2/2/2/1 for army, defense, support, overlay and economy. The first gift is military. Within a pool the three rarity weights are 6/3/1. Duplicates are legal. Gifts cost and resell for zero. Every other sale returns floor(60% of actual paid gold), including new purchases. Crafting adds the two paid amounts. Improving an item forfeits the donor's resale value. Undo restores the previous complete planning state. It cannot rewind a commitment. Undo history is session-local.

Active sites contribute to combat and settlement. Reserve space is unlimited. Storing a site removes field posts but retains its ID, roll, lane, rotation, gear and improvements. Storing an overlay detaches it. A site cannot equip the same upgrade twice. See [catalogue](CATALOGUE.md) and [recipes](RECIPES.md).

## Factions and commanders

Humans receive a ninth paid offer and fourth expansion choice. Orks can sacrifice a same-category or economic site of list value at least 12g to improve a physical site. Dwarves fuse matching definitions. Pick the recipient first to keep its keyword. Gear on the donor returns to reserve. Each level gives +22% of base output for Orks or +35% for Dwarves, linearly up to level two. Level two raises the ordinary one-socket cap to two. Rare and crafted sites already have two. Fusion and sacrifice preserve the recipient's future crafting eligibility.

| Commander | Advantage | Cost |
|---|---|---|
| General | ×1.25 recruitment | ×1.25 defense prices |
| Architect | Two extra cells in each expansion | ×1.15 physical prices |
| Merchant | ×1.25 economic gold | Four fewer starting cells |
| Castellan | ×1.35 defense HP and hit | ×0.85 recruitment |
| Alchemist | One extra socket | ×1.40 overlay prices |
| Perfectionist | ×1.50 keyword values | ×0.85 base outputs |

Shop prices round upward. The city supplies three food plus site output. Efficiency support reduces demand locally. If total demand exceeds capacity, positive-demand producers multiply their regular output by capacity / demand. Zero-demand sites run at full efficiency. Flat opening and third-wave gifts are separate. A continuing round pays the unspent bank plus 42g and the active economy's single standardized settlement, capped at 35g. Terminal reports skip the stipend. Battle duration, damage and victory have no effect on pay.

## Battle

Three permanently separate fronts each span 60 field units. The first wave deploys immediately, with subsequent waves every 14 seconds. A per-site counter retains fractional output. For example, 2.5 gives two then three, and an unmodified Siege Workshop produces one engine on wave three. A site retains credit on redirection. The selector never reads the opponent's build. New sites default to the lane with fewest assigned sources.

Both ends have four deployment columns, at 4, 8, 12 and 16 units from home. Roadblocks, gates and traps go on the road. Other defenses sit on either bank, four units off center. Each slot and each granted copy can be used once. Bank positions are symmetric and have no facing bonus. Range uses the larger coordinate difference plus 40% of the smaller. Wall and bastion fronts span the lane. A post's reach is clipped to its own front. Towers never attack structures. Garrison posts replenish up to two guards per wave, each with half post HP, melee reach and a home leash. Guards cannot attack structures or join offensive waves.

The simulation advances in tenths of a second. Troops spread across seven arrival rows and steer laterally to limit overlap. Friendly bodies can pass each other. Units approach the nearest hostile target, with siege preferring structures in reach. Barriers stop advance until destroyed. Armor multiplies incoming damage by 100 / (100 + armor). All attacks selected on one tick land before casualties and victory are checked. Splash and piercing never chain. Destroyed lanes immediately freeze. The next wave redirects both armies to the preferred unresolved lane, or divides troops by rotation among open lanes.

Each bastion has 460 HP. Two captures win after a simultaneous batch, mutual victories draw. At 108 seconds compare survivor count, then total HP including zeroes. All bastions have the same maximum so HP sums order percentage sums exactly. The next battle starts with fresh structures and troops.

## Code map

[Simulation sources](../../src/BackpackClash.Simulation/Kingdoms/) own the catalogue, spatial resolution, legal edits, wave counters, battle, campaign, snapshots and bounded planner. [Godot views](../../backpack-clash/Scripts/Kingdoms/) use the same commands and scores. The earlier battle world couples full-map navigation and headquarters. A5 adapts its fixed steps, delayed strike batch, armor and troop counters to lane-local movement. Earlier APIs and reference fixtures remain available in their original modes.
