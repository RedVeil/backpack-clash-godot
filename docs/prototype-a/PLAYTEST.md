# Prototype A · Playtest report

> This report covers the original Prototype A. The game now opens [Prototype A2](../prototype-a2/README.md). See the [A2 catalogue](../prototype-a2/CATALOGUE.md) and [new playtest results](../prototype-a2/PLAYTEST.md).

[Launch and five-minute route](README.md) · [Round-level CSV](trials.csv) · [Screenshots](screenshots/)

**The strongest choice was which building got the last useful edge.** On seed 42 the same six tiles could hold a Mill, shift 24 armor from infantry to archers, or speed both sites with a Drill yard. Replacing the Mill with the yard meant finding food elsewhere. A Plantation covered that gap for 15 gold. The decision was visible in the preview and changed the units that reached the field.

## Rendered matches

I ran Godot 4.6 stable .NET on Linux with the Compatibility renderer, Mesa llvmpipe and a virtual X display. Mouse and keyboard events drove the actual game. The screenshots are captures of that window. Times below come from the in-game report. Planning includes inspection and time waiting for input, resets on resume and is not a measure of a typical player's speed. Battles use simulation seconds independent of playback speed.

| Standard, seed 42 | Round | Planning | Battle | Deployed, own / rival | Keep damage taken / dealt | Result |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| Quick vs Vanguard, 1280×720 | 1 | resumed | 70.3 s | 17 / 26 | 1,350 / 0 | [Loss](screenshots/defeat.png) |
| | 2 | 14 s | 62.1 s | 34 / 29 | 0 / 1,350 | [Win](screenshots/recovery.png) |
| | 3 | 5 s | 62.0 s | 37 / 39 | 0 / 1,350 | Win |
| | 4 | 14 s | 64.2 s | 47 / 40 | 0 / 1,350 | [Won 3–1](screenshots/results.png) |
| Midgame vs Citadel, 1920×1080 | 1 | 6 s | 45.9 s | 41 / 19 | 0 / 1,350 | Win |
| | 2 | 1 s | 97.7 s | 82 / 77 | 1,350 / 0 | Loss |
| | 3 | 1 s | 72.1 s | 56 / 35 | 0 / 1,350 | Win |
| | 4 | 5 s | 51.9 s | 62 / 36 | 0 / 1,350 | [Won 3–1](screenshots/citadel.png) |

- **Quick.** I covered the Barracks exit with a Wall, verified that commitment selected the blocked site, undid the Wall, fought, paused, exited and resumed mid-battle. The opening defeat scarred both producers. With 99 gold I added Crossbowmen, food and armor. Both scars cleared after round two. Pikes and a Weaponsmith countered cavalry, then a [Workshop on one extra tile](screenshots/expansion.png) became a Catapult. Replaying the final fight reproduced the 64.2-second result and left the ledger unchanged. Replay seed restored the opening.
- **Midgame.** I tested camera zoom, middle-drag, fit, [two Smiths](screenshots/planning.png), [Mill relocation](screenshots/mill.png), [the rotated Smith trade](screenshots/smith-trade.png), priorities, shortage confirmation and Undo. An earlier underfed run ended 0–3. The second approach replaced the Mill with a [Drill yard](screenshots/drill-yard.png) and upgraded both producers, both Smiths and the Farm. The [Guardhouse](screenshots/upgrades.png) deployed every 1.70 s with 62 armor and 20% higher hits. I held that cluster unchanged in rounds two and three. Citadel stopped it once, despite fielding fewer troops, and its own expansion then strained its food. I expanded to [Heavy Cavalry](screenshots/cavalry.png) and a nearby Farm in round four. The table shows the final repeat of this route after improving Citadel's purchase order.
- **Readability.** The full field shows [both armies and their sites](screenshots/battle.png). Zoom reveals [individual equipment and targets](screenshots/close-up.png). I adjusted overlapping labels, clarified the exit warning and land quote, added per-site troop counts and live hit/mitigation values, and corrected the round number shown behind results.

## Reproducible Standard trials

From the repository root, run `dotnet run -c Release --project tools/ClashTrials`. The [driver](../../tools/ClashTrials/Program.cs) uses the same validated commands and committed battles as the client. Each of 18 Quick matches runs to the win or loss cap. Each battle also runs once with the two committed cities exchanged on the same battle seed. The control reports the outcome from the original player's perspective. CPU decision time is excluded. Damage is lost Keep HP, rounded to the nearest point. Land purchases are cumulative and include free credits.

| Seed | Opponent | Dense | Expand | Recover |
| --- | --- | --- | --- | --- |
| 17 | Vanguard | WWW | WWLLW | LWLL |
| 17 | Citadel | WLLL | WWW | LWWW |
| 42 | Vanguard | WWDW | WWW | LWWW |
| 42 | Citadel | WLLL | WLLL | WWW |
| 91 | Vanguard | WWLW | WWLLL | LLL |
| 91 | Citadel | WWW | WWLLW | WWW |

W means win, L loss, D draw charged to the loss cap. The three scripts each won four matches.

| Plan | Battles | Mean time | Mean damage taken / dealt | Timeouts |
| --- | ---: | ---: | ---: | ---: |
| Dense · Guardhouse, stacked Smiths, Drill yard, late bows | 22 | 70.8 s | 430 / 859 | 1 |
| Expand · more producers, nearby Farms and siege | 25 | 62.8 s | 540 / 838 | 0 |
| Recover · bank round one, then specialize and add siege | 21 | 66.3 s | 514 / 839 | 0 |

- 68 primary battles and 68 controls. Reversing sides changed **zero** outcomes. Another pass reproduced the [CSV](trials.csv) byte for byte.
- Mean 66.5 s, median 64.0 s, range 46.4–105 s. Of 68 primary battles, 46 reached one minute. One timeout occurred on seed 42, Dense vs Vanguard, round three. The two sides deployed 61 and 76 units without losing a building. The player took the draw penalty and won the next fight. Every other battle ended with a fallen Keep.
- The two proactive plans won all 12 opening battles. The banking plan lost four openers and came back to win two of those matches. On 91 vs Vanguard it lost all three. No single battle could end a fresh match.
- Dense won every Vanguard match but lost two of three against Citadel. Expansion could win on 17 against Citadel where the cluster failed. On 42 against Citadel, both proactive plans lost and the slower mixed army won. None of the three plans won everywhere. These are small, deterministic samples, and the opening favors players who spend promptly.
- The Quick walkthrough uses an explicitly placed east-facing Workshop. The driver searches for a supplied placement and can pick another location or rotation, explaining the different fourth-round duration on seed 42.

## Provisional tuning

- **Space and money.** 72–79 owned tiles with an 8×8 grass opening and a rear 4×4 Keep. 86 gold, three starting credits. The editable Midgame grants 164 gold and 14 credits after the Quick buildings, before buying its two Smiths, Mill and Range. New land costs 2 gold plus 1 per 12 acquired tiles, with credits consumed first. Stipend 34 gold and four credits, plus 16 gold and three extra credits after a loss or draw. Loot pays 2 per eligible site. New placements move free and resell for full cost. Committed sites cost 10% of the move basis rounded up, with a 20-gold basis for zero-cost specializations, and sell for 60% of total investment rounded down. Locked exit repairs are free.
- **Footprints.** Farms, Markets and towers are 2×2. Smiths, Mills and Drill yards are 2×3. Barracks occupy 3×3. The Range leaves one real corner free. Stables and Workshops are 4×2. Walls use one tile. All specializations preserve geometry. This catalogue has no extraction buildings.
- **Support.** Smiths give 24 armor across a shared edge. Armoury gives 42, Weaponsmith gives 20 plus 20% attack, Engineering Workshop gives 20 plus 20% rate. A Drill yard gives 32% rate across a three-wide, four-deep strip. Caps are 70 armor, 40% attack and 80% rate. Damage blocked is armor divided by 100 plus armor, e.g. 48 / 148. Mills add 4 food within three tiles. Gristmill adds 7, Windmill extends the range to five, Roller mill adds 5 and boosts Farm gold rate by 50%. All eligible targets benefit once per source. Only Farms receive Mill bonuses.
- **Live effects.** Terrain applies after food bonuses. Military rate multiplies its supplied fraction, rate bonus and scar factor. Destroyed sites immediately leave the network for future production. Lost support changes future waves. Deployed troops retain their original hit and armor. Full health returns next round. Destroyed military and economic buildings operate at 85% speed until they survive a fight. Applying scars to speed fixed skipped first waves and zero-gold Farm pulses.
- **Combat.** A Keep has 1,350 HP. Pikes hit cavalry for double damage. Melee cavalry gets +70% against ranged and siege units. Siege doubles structure damage. The 105-second limit compares Keep HP, then buildings destroyed. A tie consumes one loss. Slowing all movement to 32% of the underlying catalogue speed produced six expansion sweeps and four timeouts. The final 38% speed and 8-damage basic archer kept specialist bows attractive. In a late Citadel rematch, stocking food before another military upgrade raised its deployment from 22 to 36 and lengthened the fight from 42.6 to 51.9 seconds.

## Verification and limits

- .NET 8.0.428, `dotnet build BackpackClash.sln -c Release` succeeded. The test project reports 12 nullable warnings in existing tests and a Godot source generator warning. `dotnet test BackpackClash.sln -c Release --no-build` passed **502/502** with zero skips. The Debug Godot project built cleanly. The renderer reported unavailable VSync on the virtual display.
- Coverage includes geometry and the free corner, affordable openers, stack caps and removal, friendly-side projection, food after destruction, actual spawn rates and damage values, blocked exits, deferred waves, timeout rules, late CPU supply, match identity, settlement and deterministic replay. The original fixture data and parity tests are unchanged.
- Rivals follow fixed legal development plans, bank unspent gold and use stipend and land rewards. They do not read the player's layout, carry battle damage or collect battle income. Difficulty changes purchases. The trials cover Standard. Other levels have regression coverage but no comparable balance sample.
- One local save uses `user://prototype-a/v1` with its own rules fingerprint and replay version. Reopening an interrupted battle reconstructs it to the saved tick. Undo and planning time belong to the current session. Only the current report offers its battle replay. The build was exercised from the source checkout on Linux. Export packages and other platforms were not tested.
