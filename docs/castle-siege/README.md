# Castle Siege B4 · Frontiers

Choose a capital, secure its supplies and divide one army between a garrison and an invasion. Each kingdom has its own geography. A different opponent is locked in before planning each round. Planning is untimed. Both sieges run together at ten ticks per second.

[Playtest and measurements](B4-PLAYTEST.md) · [Raw trials](trials/b4/) · [B3 rules](B3.md) · [B3 playtest](B3-PLAYTEST.md) · [B2](B2.md) · [B1](B1.md)

![New match with Players first and Persistent Economy selected](screens/b4-match-setup.png)

## Launch

Install Godot 4.6 **.NET** and the **.NET 8 SDK**. The first restore needs NuGet access. With the .NET Godot executable available as `godot`, run from the repository root

```sh
git switch prototype/b-castle-siege
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --path backpack-clash
```

Alternatively import `backpack-clash/project.godot`, build C# and press F5. The branch starts at `res://scenes/CastleSiege.tscn`. The migration scene is still at `res://scenes/Main.tscn`. No account or game server is required.

## Five-minute comparison

1. **New match** → **Quick opening** → **17** → **72 × 72** → **Raiders** → **Normal** → **AI only**. Begin with **B4a Round Budget**, the default. A fresh game with an empty map starts in founding. You can open New match from there.
2. Select **Keep** to zoom. Inspect a farm and follow Food into the ledger. Try **Expand** near a visible deposit outside the cyan boundary. Green previews known gains. An Outpost or tower that reveals land commits the purchase. Use **Explore** with a connected guild to scout further.
3. **Tab** to Invasion. Select North and **80%**. The split replaces both layouts. The remaining troops defend your Keep. Use **Commit both** and confirm. Try 4× or 8× and choose an incident to follow a breach. Inspect both Keep bars when the first one falls.
4. **Next round** shows your fresh budget and orders, including any raid shortages. Review **Trim** before accepting cuts.
5. Choose **New match** again. Your settings are preselected. Change only the economy to **B4b Persistent Economy** and select **Start match**. This explicitly replaces your save. It keeps recordings. Repeat the same attack and check **Army** for survivors and replacement costs. Try disabling automatic refill before spending on growth. The two maps repeat exactly, though developed cities and armies reflect their respective spending rules.

For a hands-on start, choose **Empty kingdom**, seed 17. Place the free 4×4 Keep using a highlighted origin. Fit a woodcutter to four trees and a farm to four gold field tiles. A barracks and one full house support 20 militia. Set the military slider to 20. In B4b, the slider controls the kingdom-wide target. Check the nearest iron seam before deciding where to extend your district.

![Starting capital with farms and recruitment](screens/b4-army.png)

## Territory, discovery and construction

Compact, Standard and Large provide 48, 72 and 96 playable tiles per side. Five more tiles on each coast form the staging strips. **Swap maps** exchanges the seeds. Neither economy participates in terrain generation. Winding ridges, lakes and a branching river grow before a single founding region is selected. The generator rejects poor coasts, validates routes in 2×2 footprint space and grows resource patches on connected ground. A reachability flood from all permitted founding footprints keeps iron out of initial control.

- Dark fog covers unknown terrain. Discovered land beyond your cyan boundary is shaded. Founding, connected control and forward observation permanently reveal the home map. Basic vision extends six tiles past control. Towers see 11 tiles and outposts and fortresses see eight beyond their control radius. **F9** in a debug build toggles the full planning map for inspection. Combat visibility is temporary.
- Control spreads along walkable cardinal steps from every hub cell. Keep, Outpost, Village hall and Fortress radii are 15, 10, 13 and 11. Bridges and fords carry control. Water and peaks stop it. A relay must fit entirely inside existing control without its own influence. Disconnect a district and its sites go offline. Losing control never erases knowledge.
- A connected Scout guild enables **Explore**. Pick a dark tile within 13 tiles of control and confirm a radius-seven survey. This costs 2 points or 2 gold and 1 wood. Relocating a hub or tower costs the same survey fee. Other buildings move freely. Purchasing intelligence or discovering new land closes undo history. Newly revealing buildings and guild investments are locked against sale for that round. Budget towers and fortresses can release their stone if a quarry closes. Selling one that discovered land retains a two-point survey charge. Other new purchases are refundable. Prior seasons never refund.
- Place ordinary buildings on grass, fertile soil, rock or iron. Only woodcutters fit forests. Only barricades can occupy crossings. Mountains and deep water are impassable. Every occupied tile counts, including the rotated eight-tile archery range with its missing corner. Deposits stay under buildings. Moving or removing a building releases them.
- Collectors produce for matching tiles directly beneath their 2×2 footprint. A zero-match placement is legal and yields zero. At two workers, farms and woodcutters produce 6 food or wood per tile. Mines and quarries produce 4 iron or stone per tile. One worker halves output. Empty jobs yield nothing. Resource deposits are renewable.

## Shared production

The Keep provides 12 workers and 6 food. Each house supports eight residents, each Village hall twelve. Set residents and jobs with the site sliders or **People**. Housing uses one food per two residents rounded up at each building. Supported residents add workers. Working markets add a tax bonus. Tax is `min(12, floor(residents / 4) + min(2 × working markets, floor(residents / 8)))`.

A smith has 32 shared weapon and armor orders, one iron each. A bowyer makes 30 bows at one wood each. Each processor employs one worker per eight orders rounded up at the site. Training uses one worker per five recruits rounded up at each site. A barracks has 20 shared militia and guard slots, a range 15 archers, stables 10 knights and siege works six rams. Select any resource to trace sources and uses. Processor sliders can overbook. Correct red orders before committing.

| Unit | Food | Equipment when training | B4b gold | Footprint | HP |
|---|---:|---|---:|---|---:|
| Militia | 1 | 1 wood per pair, round up | 1 per pair | 1×1 | 54 |
| Guard | 1 | 1 weapon and 1 armor | 1 | 1×1 | 125 |
| Archer | 1 | 1 bow | 1 | 1×1 | 45 |
| Knight | 2 | 1 weapon | 1 | 2×1 | 94 |
| Ram | 1 | 3 wood | 2 | 2×2 | 230 |

### B4a · Round Budget

Start with 60 construction points. Later rounds replace unused points with 24 plus the last plan's tax, up to 36. Fifteen palisades, gates or barricades are free each round. Further sections and every stone wall use one stone. Towers cost two points and three stone. Fortresses cost ten points and five stone. See [the retained table](B3.md#territory-and-construction) for other point costs. The new radii and flexible ground rules above supersede the old table.

Every round produces the whole army from scratch. Militia wood rounds up per barracks. Unused goods and troops expire. Buildings, staffing, production orders and posts persist. **Pin / Recall** stores staffing and production by site type and location. **Trim** previews cuts to jobs, orders and excess positions. **Withdraw marked** removes only invalid posts. Raided buildings return with one season of 25% disruption to output, capacity, residents or defensive strength. Disrupted links can reduce service downstream. Penalties do not stack.

### B4b · Persistent Economy

Starting stores are 54 gold, 38 wood, 5 stone and 12 food. The ledger reads **Start + Made − Used = End**. The separate build line shows which opening materials are still available for construction. Select a row to inspect individual costs. No storage limit, decay or time-based production applies.

1. Reserve new buildings, guild investments and surveys against opening stock only. A producer can never finance its own construction. A woodcutter requires only gold. The Keep supplies two wood, six food and 22 gold each season even after a loss.
2. Count the final staffed harvest once, including new buildings. Fund housing and add this plan's tax to Keep income. Reserve equipment processing and existing soldiers' food. Orders for equipment persist until changed, so watch for unnecessary production.
3. Allocate new recruitment from remaining resources, population, jobs and training capacity. Rams, knights, guards, archers and militia have priority in that order. Sites fill by ID. Militia costs round up across the kingdom. New recruits pay food once. Survivors pay only food. Soldiers have a separate headcount ceiling of 12 plus supported residents. Training and civilian jobs share the workforce. Soldiers occupy headcount even on reserve.
4. Freeze the legal plan on commitment. At **Next round** take projected balances and subtract only actual dead soldiers from the committed army. Every survivor returns at full health, including unposted reserves. Buildings restore completely. There is no raid disruption in B4b. Combat replay uses the same frozen inputs without settling again.

**Army** shows each unit type, its current survivors, proposed recruits, free training capacity and shortfalls. **Auto refill** starts enabled. A target of 30 with 18 survivors requests 12, subject to funding. Lowering the target never deletes survivors. Switch Auto off to cancel automatic recruitment and enter one-round manual orders. The Deploy **+** button also requests missing manufactured equipment when possible. Slider targets use existing or explicitly ordered gear. Restore food or housing, adjust processing, cancel orders or explicitly **Disband 1** if necessary. Disbanding returns no resources. Adjust invalid positions with Withdraw marked or a quick split.

| Building | Gold | Wood | Stone | Iron |
|---|---:|---:|---:|---:|
| Keep | 0 | 0 | 0 | 0 |
| House | 3 | 3 | 0 | 0 |
| Woodcutter | 5 | 0 | 0 | 0 |
| Farm or quarry | 5 | 3 | 0 | 0 |
| Iron mine | 6 | 4 | 2 | 0 |
| Market or bowyer | 5 | 4 | 0 | 0 |
| Smith | 6 | 3 | 4 | 0 |
| Barracks or range | 6 | 5 | 0 | 0 |
| Stables | 7 | 5 | 3 | 0 |
| Siege works | 7 | 5 | 4 | 3 |
| Guild or outpost | 4 | 3 | 0 | 0 |
| Village hall | 8 | 6 | 2 | 0 |
| Fortress | 10 | 7 | 10 | 0 |
| Archer or bolt tower | 3 | 3 | 4 | 0 or 2 |
| Palisade or barricade | 0 | 1 | 0 | 0 |
| Gate | 0 | 2 | 0 | 0 |
| Stone wall | 0 | 0 | 1 | 0 |

## Invasion and defense

**Tab** swaps planning maps. Enemy intelligence is independent of home exploration. You always see enemy terrain and open entries. A guild reveals borders and Keep. Levels 2–5 reveal fortifications, economic and military sites, regional reports, then exact defenders. Each upgrade costs 3, 4, 5 or 6 points respectively, or that many gold plus two wood. Attacking posts remain hidden.

- Select a unit row to paint. Left-drag places units and right-drag erases. Use brush sizes or Box. Home posts require control and clear footprints. Guards can stand on gates. Enemy posts can span any combination of the four open strips, excluding corners. Both fronts spend the same army. Quick splits replace both layouts, round by type and send rams first.
- Drag walls along a continuous elbow. Gate replaces a section. Right-drag removes sections. Limits are 90 combined barrier sections and eight towers. Mountains block fire. Defenders can shoot over friendly walls. Invaders breach or detour according to footprint-specific costs. On 72 and 96, uncontested approaches far from the Keep save one or two movement ticks respectively.
- Mouse wheel zooms, middle drag or WASD pans and F fits. L toggles names in planning or switches between stacked and side-by-side views during combat. R rotates, Esc cancels and Ctrl+Z undoes an eligible edit. Space pauses both sieges. Speed, camera, incident jumps and replay never affect outcomes.

## Round and campaign scoring

Both fields complete the current deterministic tick before checking either Keep. A fallen Keep loses the round immediately. Two on the same tick mean mutual loss. A front without attackers can stop early. If both run out, or at 120 seconds, compare remaining Keep fractions by integer cross multiplication. Lower loses. Equal means both lose. **Halted** means the other Keep fell while this field was still active.

Each Crown starts at 150. Deduct **24 for a round loss**, plus **2 per raided economic, training or civic site up to 8**, plus **pressure up to 15**. Pressure is the round number when attacked plus 8 for sending no invasion. The maximum incidental loss is 23, below the losing penalty. There is no separate Keep or timeout charge. A tie charges both. At zero Crown or after round nine the higher raw score wins, including overkill. Exact equality draws.

## A new opponent every round

**Players first** is the default. The game checks your local recording library each time you enter a planning round. A match needs the **exact same round**, construction season, economy, snapshot version and balance. A round-three snapshot comes from a player who reached round three and committed a legal plan. A preset's head start counts toward its season. For example, round three of Grand siege is season seven.

- Your installation has a stable player ID. The game excludes your own recordings, every player you have already faced this campaign and your own map seed. It prefers a fresh map if several eligible people are available. Different people may have used the same popular seed. Their identities are independent of their map and recording keys.
- Both the enemy's garrison and incoming attack come from the same immutable snapshot. The opponent is locked for the whole round. Changing the library, reloading, replaying or editing your defense cannot reroll that match. Your deployed attack is remapped onto the next kingdom's legal entry lanes. Review **Invasion** before committing.
- Your town, pins, army orders and economy follow the usual rules. The two campaign Crown totals track your score against the combined opposition. **Rivals’ Crown** is shared across the run. Damage dealt to a snapshot never edits its owner's game or the next rival's buildings, roster or resources.
- If there is no eligible recording, two fresh AI kingdoms play through the preceding sieges offline. Only a kingdom that played every earlier round and still has Crown can match you. Its own casualties, production and raid effects determine what it brings. Late matches can take several seconds. If an entire group is eliminated, select **Next round** again to try fresh opponents. Your results stay saved. **AI only** uses the same rotation every round. The chosen style sets the opening AI slot. Later styles and maps vary deterministically.
- The header and results show **Player** and a short ID for a recorded opponent, or **AI** and a play style for a generated opponent. A new campaign clears the opponent history.

### Sharing snapshots

Matchmaking is local. There is no online queue or account service. In **New match → Replays → Open folder**, find the `record-<key>.json` and `city-<key>.json` files for a replay. The list shows the first eight key characters. Copy both files into the other player's recordings folder. The pair includes both original plans and can be replayed. Each player keeps their own separate `profile` folder. New arrivals can be picked starting with the next unlocked round.

[Recording library with two test players](screens/b4-match-library.png) · [Round one result](screens/b4-match-first.png) · [Round two with the other player](screens/b4-match-next.png) · [Round three after exhausting the player pool](screens/b4-match-third.png)

Older anonymous B4 recordings still replay. They cannot enter matchmaking because their author is unknown. Previous B4 saves keep their current opponent. History tracking starts with that lock.

## Saves, recordings and development

Generated rivals spend the same grants and materials. Presets simulate one to five legal building seasons before play. Recorded maps may differ in size. Normalized landings reserve legal originals then relocate large footprints first, favoring the same edge.

B4 uses `user://prototype-b/frontiers-v4/`, snapshot `castle-b4-1` and balance `frontier-1`. Earlier saves and recordings remain in their original folders. A checksummed active save captures the selected mode, locked opponent and immutable planning inputs. Completed edits, every 100 combat ticks and normal window close save the game. Reload restores planning or reconstructs both fields to the saved tick. Space resumes a paused battle. Undo history and cameras are session-only. **New match → Replays** opens recorded pairs without replacing the live save.

See [simulation rules](../../src/BackpackClash.Simulation/Siege/), [Godot presentation](../../backpack-clash/Scripts/Siege/) and [trial runner](../../tools/CastleSiegeTrials/). Edit shared stats and yields in `Catalogue.cs` and persistent prices in `Economy.cs`.
