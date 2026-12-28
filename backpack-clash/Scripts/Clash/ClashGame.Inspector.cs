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

    private string Role(string kind) => kind switch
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
        "armoury" => "+42 armor to touching military.",
        "weaponsmith" => "+20 armor and +20% attack.",
        "engineeringWorkshop" => "+20 armor and +20% speed.",
        "academy" => "+32% speed in the 3 × 4 strip.",
        "temple" => "+4 food to farms within 3 tiles.",
        "hospital" => "+7 food to farms within 3 tiles.",
        "warShrine" => "+4 food to farms within 5 tiles.",
        "sanctuary" => "+5 food and +50% farm gold rate.",
        "infirmary" => "Radius 3. Heal 2 HP/s up to 50% HP.",
        "signal" => "Radius 2. +1 recruit at 12 and 24s.",
        "lookout" => "Radius 3. +2 ranged and tower reach.",
        "quarry" => "Radius 3. +6 armor per rock or mineral.",
        "toll" => "Radius 2. +1 gold per economy pulse.",
        "wall" => "Diverts invaders. Leave exits clear.",
        _ => "Replaces the current building."
    };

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
        int y = 471;
        foreach (var option in BuildingUpgrade.UpgradeOptions(_config, b.Kind))
        {
            ActionButton(new UpgradeBuildingCommand(b.Id, option.Into), $"{option.Label}     ·     {option.Cost}g", 993, y, 270);
            y += 38;
        }
        var sell = new SellBuildingCommand(b.Id);
        if (draw)
        {
            Button($"Move   {PlacementRuntime.MoveFee(Run, b)}g", 993, 600, 128, 33, MoveSelected, size: 14);
            Text("Hover an action to preview", 993, 593, 13, Muted);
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
            if (view.Food.Summary.Demand == 0) Line("Add a farm and a Barracks.", Red);
            Line(" ");
            Line("Support affects all valid targets.", Gold);
            Line("Stack Smiths for tougher troops.");
            Line("Rotate a drill yard to speed waves.");
            Line("Mills increase local food capacity.");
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
            Line("Water and rock block construction.");
            Line("Full fertile coverage adds 50% food.");
            Line("Right click to finish.", Muted);
        }
        else
        {
            var spec = _config.Buildings[kind];
            var info = focus == null || _shopHover != null ? null : view.Buildings.GetValueOrDefault(focus);
            var rotated = Simulation.Geometry.FootprintGeometry.RotateFootprint(spec.Footprint, info?.Site.Rot ?? _rotation);
            Text(spec.Label, 992, 101, 22, Accent(kind), 206);
            Text($"{rotated.W} × {rotated.H}", 1208, 100, 15, Muted);
            Line(Role(kind), Gold);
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
                else Line($"Needs {_config.Food!.Demands[kind]} food   ·   {spec.Interval}s / unit");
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
                Line("Stacks once per source and target.");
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
                Line($"Site #{info.Site.Id.Split('-')[^1]}    ·    {spec.Hp} HP", Muted);
                foreach (var item in Kit.On(info.Site.Id)) Line($"Slot {item.Slot + 1}   ·   {Equipment.Spec(item.Kind).Name}", Gold);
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
        (b.Regen > 0 ? $"+{b.Regen} HP/s " : "") + (b.Reach > 0 ? $"+{b.Reach} reach " : "") +
        (b.Signals > 0 ? $"+{b.Signals} at 12 & 24s " : "") + (b.Gold > 0 ? $"+{b.Gold} gold " : "") +
        (b.Armor > 0 ? $"+{b.Armor} armor " : "") + (b.Food != 0 ? $"{b.Food:+0;-0} food " : "") +
        (b.Haste > 0 ? $"+{b.Haste}% rate " : "") + (b.Power > 0 ? $"+{b.Power}% hit" : "");
}
