using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.Clash;

public partial class ClashGame
{
    private static string Wave(BuildingOutput b) =>
        double.IsInfinity(b.WaveSeconds) ? "idle" : $"{b.WaveSeconds:0.##}s";

    private static string Production(int wave, double seconds) =>
        double.IsInfinity(seconds) ? "idle" : $"{wave} every {seconds:0.##}s";

    private string Role(string kind, bool advanced) => kind switch
    {
        "keep" => "Protect this Keep to stay in the fight.",
        "farm" => "Feeds nearby troops. Mills add food.",
        "plantation" => "More food and gold per cycle.",
        "ranch" => "Feeds a wider area. Faster income.",
        "supplyDepot" => "Long reach for distant producers.",
        "merchantGuild" => "Frequent small gold payments.",
        "tradingPost" => "Wider food reach and more gold.",
        "treasury" => "Maximum income. No food.",
        "market" => "Invest in gold for later rounds.",
        "tower" or "magicTower" => "Fires at visible invaders.",
        "mortar" or "archerTower" => "Long reach. Needs a clear shot.",
        "flameTower" or "frostTower" => "Rapid fire. Needs a clear shot.",
        "cannon" or "lightningTower" => "Heavy hits. Needs a clear shot.",
        "barracks" => "Front line. Screens fragile archers.",
        "guardhouse" => "Faster waves of front-line guards.",
        "pikemenCamp" => "Long reach. Double vs cavalry.",
        "raiderCamp" or "skirmishers" => "Hunts loot-bearing buildings first.",
        "archery" => "Ranged fire. One free corner.",
        "crossbowmen" => "Heavy bolts from behind your line.",
        "longbowmen" => "Longest infantry reach.",
        "stables" or "heavyCavalry" or "lightCavalry" => "Fast. +70% vs ranged and siege.",
        "mountedArchers" => "Fast bowmen hunt enemy troops.",
        "workshop" or "batteringRam" or "catapultWorks" => "Ignores troops. Double vs buildings.",
        "siegeBallista" => "Dual targets. Double vs buildings.",
        "smithy" => "+24 armor to touching military.",
        "armoury" when advanced => "+52 armor to military within 2.",
        "armoury" => "+42 armor to touching military.",
        "weaponsmith" when advanced => "+30 armor and +30% hit within 2.",
        "weaponsmith" => "+20 armor and +20% attack.",
        "engineeringWorkshop" when advanced => "+30 armor and +30% rate within 2.",
        "engineeringWorkshop" => "+20 armor and +20% speed.",
        "academy" => "+32% speed in the 3 × 4 strip.",
        "temple" => "+4 food to farms within 3 tiles.",
        "hospital" when advanced => "+9 food to farms within 4 tiles.",
        "hospital" => "+7 food to farms within 3 tiles.",
        "warShrine" when advanced => "+6 food to farms within 6 tiles.",
        "warShrine" => "+4 food to farms within 5 tiles.",
        "sanctuary" when advanced => "+7 food and +60% farm gold rate.",
        "sanctuary" => "+5 food and +50% farm gold rate.",
        "infirmary" => "Radius 3. Heal 2 HP/s up to 50% HP.",
        "signal" => "Radius 2. +1 recruit at 12 and 24s.",
        "lookout" => "Radius 3. +2 ranged and tower reach.",
        "quarry" => "Radius 3. +6 armor per rock or mineral.",
        "toll" => "Radius 2. +1 gold per economy pulse.",
        "wall" => "Diverts invaders. Leave exits clear.",
        "house" => "Radius 2. One House bonus per site.",
        "hunter" or "forager" or "trapper" => "Mint grounds within 3. Up to +6 food.",
        "mushroom" or "cellar" or "tunnel" => "+2 near a Mine, +2 near a Foundry (2).",
        "mine" or "silo" or "vein" => "Rock allowed. +1g per pair, round up.",
        "kiln" or "steel" when advanced => "Troop armor (4). Mines within 2 boost it.",
        "forge" or "kiln" or "steel" => "Troop armor (3). Mines within 2 boost it.",
        "guild" => "Radius 2. II +15% hit, III +25%.",
        "drum" => "Radius 2. +20% recruitment.",
        "march" when advanced => "Radius 3. +40% recruitment.",
        "march" => "Radius 2. +30% recruitment.",
        "rage" when advanced => "Radius 3. +32% hit.",
        "rage" => "Radius 2. +22% hit.",
        "shaman" => "Radius 3. +2 HP/s and bonus waves.",
        "pit" => "+8% hit per troop site (2), max 24%.",
        "scrap" or "salvage" or "mess" => "Trade scrap for gold and local food.",
        "guildHall" => "Trade hub. House adds 2g per cycle.",
        "stoneWall" or "fence" => "Friendly towers shoot over this wall.",
        _ when _config.Buildings[kind].IsTower => "Fires at visible invaders.",
        _ when _config.Buildings[kind].Spawns is { } unit => TroopRole(_config.Units[unit]),
        _ => "Local support."
    };

    private static string TroopRole(UnitDefinition unit) =>
        Armies.Breaker(unit.Id) ? "+65% vs heavy or 25+ armor." :
        unit.Role == UnitRoleKind.AntiCav ? "Deals double to mounted troops." :
        unit.Role == UnitRoleKind.Siege ? unit.TargetsUnits ? "Dual targets. Double vs buildings." : "Buildings only. Double vs buildings." :
        Armies.Cavalry(unit.Id) && unit.AttackKind == UnitAttackKind.Melee ? "+70% vs ranged and siege." :
        unit.Order == UnitOrderKind.Loot ? "Raids loot-bearing sites first." :
        unit.AttackKind == UnitAttackKind.Ranged ? "Hunts troops from behind your line." :
        Armies.Heavy(unit.Id) ? "Heavy front line. +15 base armor." : "Front line. Screens fragile archers.";

    private GameplayCommand? InspectControls(PlacedBuilding b, bool draw)
    {
        GameplayCommand? hover = null;
        if (b.Kind == "keep") return null;
        void ActionButton(GameplayCommand command, string title, int x, int y, int w, bool active = false)
        {
            if (new Rect2(x, y, w, 33).HasPoint(_mouse)) hover = command;
            if (draw) Button(title, x, y, w, 33, () => Apply(command), active, size: 14);
        }
        if (_config.Buildings[b.Kind].IsMilitary)
        {
            if (draw) Text("FOOD PRIORITY", 994, 416, 13, Muted);
            int i = 0;
            foreach (var priority in new[] { FoodPriority.High, FoodPriority.Normal, FoodPriority.Low })
                ActionButton(new SetFoodPriorityCommand(b.Id, priority), priority.ToString(),
                    993 + 92 * i++, 425, 86, priority == b.Priority);
        }
        int y = 464;
        var options = Armies.Options(_config, Run.City, b.Kind);
        foreach (var option in options)
        {
            bool exclusive = Armies.Exclusive(option.Into) != null;
            ActionButton(new UpgradeBuildingCommand(b.Id, option.Into),
                $"{(exclusive ? "★ " : "")}II   {option.Label}    ·    {option.Cost}g", 993, y, 270, exclusive);
            y += 33;
        }
        if (Kit.Level(b.Id) == 2)
        {
            int cost = Armies.AdvanceCost(_config.Buildings[b.Kind], Kit.Army!.Commander);
            ActionButton(new AdvanceSite(b.Id), $"Advance to III    ·    {cost}g", 993, y, 270, true);
            if (draw) Wrap(Armies.AdvanceText(_config.Buildings[b.Kind]) + ". Opens slot 2.", 994, 522, 270);
        }
        if (draw && options.Count is > 0 and < 4)
        {
            var locks = BuildingUpgrade.UpgradeOptions(_config, b.Kind).Where(o => options.All(a => a.Into != o.Into));
            foreach (var locked in locks)
            {
                if (y > 572) break;
                Text($"{locked.Label}   /   {Armies.Exclusive(locked.Into)!.Name} only", 993, y + 16, 13, Muted, 270);
                y += 19;
            }
        }
        var sell = new SellBuildingCommand(b.Id);
        if (draw)
        {
            Button($"Move   {PlacementRuntime.MoveFee(Run, b)}g", 993, 600, 128, 33, MoveSelected, size: 14);
        }
        ActionButton(sell, $"Sell   +{GameplayCommands.Evaluate(Run, sell).GoldDelta}g", 1128, 600, 135);
        return hover;
    }

    private void DrawInspector(Proposal? proposal)
    {
        Box(973, 64, 307, 589, Ink);
        var selected = Selected;
        if (selected != null && _tool == null) InspectControls(selected, true);
        string? kind = _shopHover ?? (_tool is null or "move" ? selected?.Kind : _tool);
        if (proposal?.Command is UpgradeBuildingCommand upgrade) kind = upgrade.Into;
        var lines = new List<(string Text, Color Color)>();
        void Line(string text, Color? color = null) => lines.Add((text, color ?? Paper));
        string? focus = proposal?.Quote.BuildingId ?? _selected;
        var view = proposal?.Layout ?? _layout;
        string Name(string id)
        {
            var site = view.Buildings.GetValueOrDefault(id)?.Site ?? _layout.Buildings[id].Site;
            return _config.Buildings[site.Kind].Label + " " + id.Split('-')[^1];
        }
        if (kind == null)
        {
            Text("Battle plan", 992, 105, 23, Gold);
            Line("Break the enemy Keep.", Mint);
            Line("Win 5 before losing 5.");
            Line(" ");
            Line("Choose a card, then click land.");
            Line("Green arrows mark troop exits.");
            Line("Click a building for upgrades.");
            Line("Gold outlines your territory.");
            Line("G opens Gear. L toggles labels.");
            Line(" ");
            Line("YOUR ARMY   /   seconds per wave", Gold);
            foreach (var b in view.Buildings.Values.Where(b => b.Consumer != null))
                Line($"{Name(b.Site.Id)}    {Wave(b)}    {b.Consumer!.Received:0.#}/{b.Consumer.Consumer.Demand} food",
                    b.Consumer.Unsatisfied > 1e-6 ? Red : Mint);
            if (view.Food.Summary.Demand == 0) Line("Add food and a troop producer.", Red);
            Line(" ");
            Line("Support affects all valid targets.", Gold);
            Line("Hover either commander for traits.");
            Line("Specialize at II. Advance for slot 2.");
            Line("Stars mark commander branches.");
            Line(" ");
            Line("Scars slow production to 85%.");
            Line("Survive the next fight to recover.");
            Line("Ctrl+Z undoes a planning action.", Muted);
        }
        else if (kind is "buy" or "clear")
        {
            Text(kind == "buy" ? "Expand" : "Clear forest", 992, 105, 23, Gold);
            Line("Buy 3×3 sectors along an owned edge.");
            Line($"Next sector   {Price.Price} gold   ·   {Price.FreeUnlocks} credits");
            Line("Credits are used automatically.");
            var paid = TileLand.LandPrice(Run.City.Territory, Run.Procedural.FullMap.Pricing, 0);
            Line($"Current rate without credits   {paid.Price}g");
            Line($"Price rises in {Price.Remaining / 9} purchases.");
            Line(" ");
            if (kind == "buy" && Board.HasPoint(_mouse))
            {
                var cell = Cursor();
                var tiles = SectorLand.Cells(SectorLand.Anchor(cell.X, cell.Y)).Select(c =>
                    Simulation.Territory.FullMapRuntime.MapTileAt(Map, new(c.X, c.Y))?.Terrain).ToArray();
                int clear = tiles.Count(t => t is "grass" or "fertile" or "mineral");
                Line($"{clear} ready   ·   {tiles.Count(t => t == "forest")} forest   ·   {tiles.Count(t => t is "water" or "rock")} blocked", Mint);
                Line($"{tiles.Count(t => t == "fertile")} fertile   ·   {tiles.Count(t => t == "mineral")} mineral", Gold);
            }
            Line("Forest must be cleared to build.");
            Line("Only Mines can cover rock.");
            Line("Fertile land boosts Human Farms.");
            if (proposal?.Layout != null)
                foreach (var (id,before,after) in _layout.Changes(view))
                    if (before?.Producer != null && after?.Producer != null &&
                        before.Producer.Source.Effective != after.Producer.Source.Effective)
                        Line($"{Name(id)}   {before.Producer.Source.Effective:0.#}  ›  {after.Producer.Source.Effective:0.#} food", Red);
            Line("Right click to finish.", Muted);
        }
        else
        {
            var spec = _config.Buildings[kind];
            var info = focus == null || _shopHover != null ? null : view.Buildings.GetValueOrDefault(focus);
            var rotated = Simulation.Geometry.FootprintGeometry.RotateFootprint(spec.Footprint, info?.Site.Rot ?? _rotation);
            Text(spec.Label, 992, 101, 22, Accent(kind), 206);
            Text($"{rotated.W} × {rotated.H}", 1208, 100, 15, Muted);
            var state = proposal?.State ?? Run;
            var kit = state.City.Kit!;
            if (info != null && proposal?.State == null && proposal?.Layout != null)
                Line("Projected output   ·   cannot afford", Red);
            else if (info != null && Equipment.Eligible(kind))
                Line($"Level {kit.Level(info.Site.Id)}   ·   {kit.On(info.Site.Id).Count()} / {kit.Slots(_config, info.Site)} gear   ·   {Armies.EffectiveBuilding(_config, state.City, info.Site).Hp} HP", Mint);
            if (proposal?.Command is UpgradeBuildingCommand change)
            {
                Line($"III   {Armies.AdvanceCost(spec, Kit.Army!.Commander)}g   ·   unlocks slot 2", Gold);
                Line(Armies.AdvanceText(spec), Gold);
                foreach (var item in Kit.On(change.BuildingId).Where(i => !Equipment.FitsSite(_config, kind, i.Kind)))
                    Line($"{Equipment.Spec(item.Kind).Name} returns to bag", Red);
            }
            bool advanced = info != null && kit.Level(info.Site.Id) == 3;
            Line(Role(kind, advanced), Gold);
            if (kind == "house") Line($"+2 food, +{Kit.Army!.Commander switch { Commander.Merchant => 2, _ => 1 }}g to Markets, +10% rate.");
            if (SupportMap.Family(_config, kind) == "forge")
            {
                Line($"{(kind == "steel" ? 28 : 15) + (Kit.Army!.Commander == Commander.Forge ? 12 : 0)} armor   ·   {(kind == "kiln" ? 18 : 0) + (advanced ? 10 : 0)}% rate before Mine");
                Line("Mine boost   +10 armor, +12% rate", Muted);
            }
            if (SupportMap.Family(_config, kind) == "hunter")
                Line($"Wilderness   +{(info == null ? 0 : view.Support.Links.Where(l => l.Target == info.Site.Id && l.Item == null).Sum(l => l.Food))} food   ·   forest counts ×6", Mint);
            if (SupportMap.Family(_config, kind) == "mine" && info != null)
                Line($"{SupportMap.Deposits(_config, info.Site, state.City.Territory.Map!)} owned deposits   ·   includes site", Mint);
            if (info != null && proposal?.Command is UpgradeBuildingCommand or AdvanceSite &&
                _layout.Buildings.TryGetValue(info.Site.Id, out var current) && current.Consumer != null)
                Line($"Was {current.Bonus.Wave} / {Wave(current)}   ·   {current.Damage:0.#} hit   ·   {current.Consumer.Consumer.Demand} food", Muted);
            if (proposal?.Command is SellBuildingCommand) Line("After sale", Red);
            if (spec.Spawns is { } unit)
            {
                var u = (info?.Bonus ?? Support.None).Apply(_config.Units[unit]);
                Line($"{u.Label}   {u.Hp:0.#} HP  ·  {info?.Damage ?? u.Damage:0.#} hit  ·  reach {u.AttackRange}");
                Line($"Attack {u.Interval:0.##}s   ·   move {u.Speed:0.#} tiles/s", Muted);
                if (info?.Consumer is { } food)
                {
                    if (u.AttackBuildings) Line($"Structure hit   {info.Bonus.BuildingDamage(u):0.#}", Muted);
                    Line($"Food {food.Received:0.#}/{food.Consumer.Demand}   ·   {Production(info.Bonus.Wave, info.WaveSeconds)}",
                        food.Unsatisfied > 1e-6 ? Red : Mint);
                    var bonus = info.Bonus;
                    Line($"Armor {bonus.Armor}/{Support.ArmorCap}   ·   blocks {bonus.Reduction:0%}");
                    Line($"Rate +{bonus.Haste}% (max {Support.HasteCap}%)   Hit +{bonus.Power}% (max {Support.PowerCap}%)");
                }
                else Line($"Base   {_config.Food!.Demands[kind]} food   ·   {spec.SpawnCount} every {spec.Interval}s");
            }
            else if (spec.IsTower)
            {
                Line($"{info?.Damage ?? spec.Damage:0.#} hit / {info?.WaveSeconds ?? spec.Interval:0.##}s   ·   reach {spec.Range + (info?.Bonus.Reach ?? 0)}");
                Line("Deals 80% extra damage to siege.", Mint);
            }
            else if (spec.IsEco)
            {
                var prod = _config.Food!.Producers[kind];
                Line($"Food {info?.Producer?.Source.Effective ?? prod.Capacity:0.#}   ·   radius {info?.Producer?.Source.Range ?? prod.Range}", Mint);
                Line($"+{info?.GoldPulse ?? spec.GoldPulse} gold every {info?.WaveSeconds ?? spec.Interval:0.##}s");
            }
            else if (spec.Category == BuildingCategory.Support)
            {
                Line(kind == "academy" ? "R rotates the gold strip." : "Gold tiles show reach.", Muted);
                if (kind != "house") Line("Stacks once per source and target.");
                if (kind == "quarry") Line("4 deposits max, 70 total armor cap.");
                if (kind == "signal") Line("Supplied sites only. Two posts max.");
                if (kind == "infirmary") Line("Stacks up to 6 HP/s per troop.");
                if (kind == "toll") Line("Total extra gold capped at 4 per pulse.");
                if (kind == "lookout") Line("Stacks up to +4 before equipment.");
            }
            if (info?.Site.Scarred == true) Line($"Scarred   ·   {_config.ScarYield:0%} speed", Red);
            if (proposal?.Layout != null)
            {
                bool header = false;
                foreach (var (id, a, b) in _layout.Changes(view))
                {
                    if (a != null && b != null && _config.Buildings[b.Site.Kind].IsTower)
                    {
                        Line(Name(id), Mint);
                        Line($"Hit   {a.Damage:0.#} / {Wave(a)}   ›   {b.Damage:0.#} / {Wave(b)}");
                        Line($"Reach   {_config.Buildings[a.Site.Kind].Range + a.Bonus.Reach}   ›   {_config.Buildings[b.Site.Kind].Range + b.Bonus.Reach}");
                        continue;
                    }
                    if (a?.Consumer == null && b?.Consumer == null && a?.Producer == null && b?.Producer == null) continue;
                    if (!header) Line("BEFORE   ›   AFTER", Gold);
                    header = true;
                    static string Value(BuildingOutput? v) => v == null ? "—" : v.Consumer != null
                        ? $"{v.Consumer.Received:0.#} food / {Wave(v)}" : $"{v.Producer!.Allocated:0.#} of {v.Producer.Source.Effective:0.#}";
                    Line(Name(id), Mint);
                    Line($"{Value(a)}   ›   {Value(b)}");
                    if (a?.Producer != null && b?.Producer != null &&
                        (a.WaveSeconds != b.WaveSeconds || a.GoldPulse != b.GoldPulse))
                        Line($"Gold   {a.GoldPulse} / {Wave(a)}   ›   {b.GoldPulse} / {Wave(b)}");
                    if (a != null && b != null && a.Bonus.Armor != b.Bonus.Armor)
                        Line($"Armor   {a.Bonus.Armor}   ›   {b.Bonus.Armor}");
                    if (a?.Damage != b?.Damage && a?.Consumer != null && b?.Consumer != null)
                        Line($"Hit   {a.Damage:0.#}   ›   {b.Damage:0.#}");
                    if (a?.Consumer != null && b?.Consumer != null && !a.Consumer.Suppliers.SequenceEqual(b.Consumer.Suppliers))
                    {
                        static string Routes(ConsumerSupply supply) => supply.Suppliers.Length == 0 ? "—" :
                            string.Join(" ", supply.Suppliers.Where(t => t.Amount > 1e-6).Select(t => $"#{t.Link.Producer.Split('-')[^1]} {t.Amount:0.#}"));
                        Line($"From   {Routes(a.Consumer)}");
                        Line($"Now   {Routes(b.Consumer)}");
                    }
                }
            }
            if (info != null)
            {
                if (!Equipment.Eligible(kind)) Line($"{Armies.EffectiveBuilding(_config, state.City, info.Site).Hp} HP", Muted);
                foreach (var item in kit.On(info.Site.Id).Where(i => Equipment.FitsSite(_config, kind, i.Kind))) Line($"Slot {item.Slot + 1}   ·   {Equipment.Spec(item.Kind).Name}", Gold);
                foreach (var source in view.Support.Links.Where(l => l.Target == focus))
                    Line($"{(source.Item is { } gear ? Equipment.Spec(gear).Name : Name(source.Source))}   {BonusText(source)}", Mint);
                foreach (var link in view.Support.Links.Where(l => l.Source == focus && l.Target != focus))
                    Line($"{Name(link.Target)}   {BonusText(link)}", Mint);
                if (spec.Category == BuildingCategory.Support && !view.Support.Links.Any(l => l.Source == focus))
                    Line("No eligible targets in range.", Red);
                foreach (var t in view.Food.Transfers.Where(t => t.Amount > 1e-6 && (t.Link.Consumer == focus || t.Link.Producer == focus)))
                    Line($"{Name(t.Link.Producer)}  ›  {Name(t.Link.Consumer)}   {t.Amount:0.#}", Blue);
            }
            if (_tool != null || _shopHover != null)
            {
                Line(" ");
                Line("R rotates. Right click cancels.", Muted);
                Line("Placement buys adjacent sectors", Muted);
                Line("and clears forest at quoted cost.", Muted);
            }
        }
        int capacity = selected != null && selected.Kind != "keep" && _tool == null ? 12 : 23;
        _maxScroll = Math.Max(0, lines.Count - capacity);
        _scroll = Math.Min(_maxScroll, _scroll);
        int y = 135;
        foreach (var (text, color) in lines.Skip(_scroll).Take(capacity))
        {
            Text(text, 993, y, 15, color, 272);
            y += 21;
        }
        if (_maxScroll > 0) Text($"Tab for more   {_scroll + 1}–{_scroll + capacity} of {lines.Count}", 993, y, 12, Gold);
    }

    private static string BonusText(Bonus b) =>
        (b.Speed > 0 ? $"+{b.Speed}% move " : "") + (b.Relief > 0 ? $"-{b.Relief} demand " : "") +
        (b.Regen > 0 ? $"+{b.Regen} HP/s " : "") + (b.Reach > 0 ? $"+{b.Reach} reach " : "") +
        (b.Signals > 0 ? $"+{b.Signals} at 12 & 24s " : "") + (b.Gold > 0 ? $"+{b.Gold} gold " : "") +
        (b.Armor > 0 ? $"+{b.Armor} armor " : "") + (b.Food != 0 ? $"{b.Food:+0;-0} food " : "") +
        (b.Haste > 0 ? $"+{b.Haste}% rate " : "") + (b.Power > 0 ? $"+{b.Power}% hit" : "");
}
