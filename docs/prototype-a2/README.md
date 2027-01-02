# Prototype A2 · Spatial Buildcraft and Slottable Upgrades

Win five battles before five defeats. Your city, inventory and gold carry over. Each round you can reshape the army by changing where you build, what you feed and which equipment goes to each site. A match takes five to nine rounds. Planning has no timer.

[All 48 building entries and 35 items](CATALOGUE.md) · [Playtest and balance report](PLAYTEST.md) · [Round data](trials.csv) · [Screenshots](screenshots/)

![A 16-building Orchard city in round seven. The two new Pikemen Camps have different equipment.](screenshots/expanded-city.png)

## Launch

Use the repository checkout, the .NET 8 SDK and **Godot 4.6 .NET**. Keep the fixtures beside the project. Open `backpack-clash/project.godot`, wait for import, build C# and press **F5**. Alternatively, run these commands from the repository root, substituting your Godot .NET executable for `godot`.

```sh
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash
```

[Match setup](screenshots/setup.png) offers seeds 17, 42 and 91. **Quick** gives you a Farm, a supplied Barracks and 60 gold. **Keep only** gives you 102 gold and a clean slate. Both start with one sector credit. **Midgame** gives you two Smiths, a Mill and two troop families. Midgame and the three demos start from 172 gold before construction, with two initial credits, a rival two stages ahead and, in the demos, pre-equipped gear and levels.

## Five-minute playtest

1. Choose **91 / Economy / Standard / Volley**. Pick the Archery Range in **Gear**. Remove Long Sight with **×**, then drag it from the bag over slot three. Check the change to range and attack time before releasing. Blast Arrows and Piercing Bolts can both trigger on one direct hit.
2. Switch to **Build** with **G**. Click **Sector** and hover at **19,10**. Coordinates appear above the board. The preview shows seven mineral tiles, nine usable tiles and a cost of one credit. Buy the [sector](screenshots/sectors.png), right-click to stop buying and select **Stoneworks**. Place it with the cursor at **19,13**. The preview should show 24 armor for the archers.
3. Select the Archery Range and specialize it into **Crossbowmen**. Select the Barracks and specialize it into **Guardhouse**. Both keep their gear. Return to **Gear**, open the Guardhouse's third slot for 20 gold and take **Last Stand** as the free item. Click slot three. This route leaves 6 gold. With the Lookout and Long Sight, your crossbows have 13 reach and a 1.8 s attack interval.
4. Click **Fight**. Pause with **Space**, zoom into the front line and hover a unit. Check its equipment, current HP, armor reduction, attack and target. Step with **→**, resume or use **Finish** to calculate the rest. Inspect the report and use **Watch replay** to review without spending or settling twice.
5. On the next turn, try moving the Stoneworks or taking the Lookout's Extended Reach away. Compare support links and decide which coverage is worth keeping. Pin a card, reroll, then go to **Menu** and **Resume** to check the held offer and inventory.

![Placing the Stoneworks beside the mineral field changes armor from zero to 24](screenshots/planning.png)

## Three editable equipment builds

| Opening | What to compare | Try changing |
|---|---|---|
| **Twins** | Identical Barracks. Conscription, War Drums and Poisoned Steel give six recruits per 7.5 s cycle. Elite Training, Heavy Plating and Vampiric Blade give one tough guard per 4.05 s. | Swap a pair of items. Rotate a site to leave room for cavalry, then try Military District between two military neighbors. [Later layout](screenshots/twins.png) |
| **Volley** | A Lookout reaches across a shield line. Archers combine splash, piercing and extra reach. | Exchange Long Sight for a shorter firing interval or spread the ranged items across two sites. [Equipment preview](screenshots/equipment.png) |
| **Orchard** | Fertilizer, Caravan and Tax Office share a fertile Farm. A Toll house and Market help fund Black Powder siege and charging cavalry. | Against Elite on 91, convert income to pikes. Compare an early rush with delaying a purchase. [Opening](screenshots/orchard.png) · [Recovery](screenshots/pikemen.png) |

### Expansion and food

Each 30×30 city starts with 135 tiles. Six seeded sectors surround a 9×9 court with a fertile patch at 12,19. Sector purchases must touch an owned edge and keep the remaining land accessible from the outside. A sector is 3×3. Grass, mineral and fertile ground are ready for construction. Forest costs 5 gold per cleared tile. Water and rock stay blocked. Placing or moving can acquire adjoining sectors and clear the footprint in one quoted action. If an exit has no path, change the layout or rotate before committing.

Credits pay first. A sector costs 7 gold without a credit, rising by 3 every three acquisitions including free ones. Gain a credit after an even round or a defeat or draw, at most one per round. Buying space changes the price of later growth. Leave space for exits and keep a path toward the arrow pointing to the enemy.

Food comes only from reachable sources. Inspect **Build** to see suppliers and adjust priority. At equal priority the allocator balances the fraction supplied. A site receiving 3 of 4 food produces at 75% speed. A site receiving zero is idle. Unused food elsewhere cannot fix an out-of-range site. Destruction immediately changes supply and bonuses for future recruits.

### Shop and inventory

- Take one free choice from three each round. Skipping it forfeits the pick. Five paid offers cost 8–18 gold each. **Pin** keeps an offer through round changes and 5-gold rerolls. Rerolls leave free choices alone.
- Offers use the seed, round, reroll count, active sites and pins. Free picks and the first four paid positions favor compatible sites missing that item. The last position can suggest a different strategy. Items can wait in the bag.
- Click or drag from the bag, another site or a shop card. Mint highlights show compatible targets. A map drop uses the first free slot or replaces slot one if full. Use the numbered slots for precise swaps. When both items fit, they trade places. Otherwise the displaced item returns to the bag. **×** also stows an item.
- Each copy belongs to one site or the bag. A site accepts one of each kind. Transfers are free while planning. Equipment dots show occupied slots. Specialization keeps compatible items and returns the others. Selling returns every item. Uncommitted sites refund the full building, specialization and slot cost. Previously committed sites refund 60%, rounded down.
- Level one has one slot. Level two costs 12 gold and level three costs another 20. The game only offers levels you can fill with distinct compatible items. Military sites and Farms support all three. Specialization changes the role independently of slot level.

![Preview of adding Long Sight to a Crossbowmen site](screenshots/equipment.png)

### Combat and opponents

Both cities fight on one 72×30 map with a 12-column crossing. The opening courts sit toward the front of the enlarged maps. Breaking a Keep ends the battle. At 112 seconds the healthier Keep wins, then the side that destroyed more buildings. A draw counts toward the loss limit. You keep unspent gold, production earnings, 2 gold per loot-bearing building destroyed and a stipend of 42 on a win or 62 otherwise. Buildings return at full HP. Destroyed sites that can scar operate at 85% speed until they survive a battle.

| Setup choice | Rival | Plan |
|---|---|---|
| Swarm | Vanguard | Guardhouses, synchronized reinforcements, extra bodies |
| Ranged | Citadel | Crossbowmen, screening infantry and Lookout coverage |
| Elite | Legion | Heavy Cavalry, Smiths and high-value equipment |
| Economy | Guild | Treasury, Toll house, pikes and archers |
| Siege | Siege | Rams, infantry escorts, Infirmary and structure damage |

Rivals follow reproducible plans using the same purchase and placement rules. Relaxed delays initial building purchases and skips paid gear. Standard buys up to one paid item per round. Veteran can reroll and buy several. Difficulty changes decisions without changing troop stats. See the [limitations of the opponent economy](PLAYTEST.md#limits).

### Controls and saves

| Action | Input |
|---|---|
| Place, buy, select or equip | Left click. Dragging works for items. Right-click cancels. |
| Build / Gear, labels, more inspector lines | G, L, Tab or wheel over the inspector |
| Rotate, move selected site, undo | R, M, Ctrl+Z |
| Zoom, pan, fit | Wheel, middle drag, F |
| Commit or advance a report | Enter. A second confirmation can skip a free choice or accept a shortage. |
| Pause, step, change speed | Space, right arrow while paused, − / + from 0.25× to 8× |
| Calculate the remaining fight, leave replay | Finish, End replay |
| Save and leave | Menu during planning, Save & exit during battle. Esc cancels an action first. |

A2 uses one offline autosave under `user://prototype-a/v2`. Resume restores the match, offers, reservations, levels and equipment. An interrupted fight resumes paused. Undo history and camera position are local to the planning session. Starting another match asks before replacing an active run. **Replay seed** starts fresh. Original A saves remain in their separate directory.

![Both armies fight on one field. Hovering Heavy Cav shows its three items.](screenshots/battlefield.png)
