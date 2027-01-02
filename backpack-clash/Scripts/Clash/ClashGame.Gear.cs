using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.Clash;

public partial class ClashGame
{
    private bool _gear;
    private int _page;
    private int? _held;
    private Vector2? _press;
    private Loadout Kit => Run.City.Kit!;
    private Item? Held => Kit.Items.FirstOrDefault(i => i.Id == _held);
    private static Rect2 SlotBox(int slot) => new(992, 156 + slot * 37, 232, 32);
    private static readonly Rect2 Stow = new(992, 306, 270, 31);

    private void TabMode(bool gear)
    {
        var site = _selected;
        Cancel();
        _gear = gear;
        _selected = site;
    }

    private void Pick(int id)
    {
        _held = id;
        _press = _mouse;
        _message = "";
    }

    private void Buy(TakeItem take)
    {
        var old = Kit;
        Apply(take);
        if (old == Kit) return;
        Pick(Kit.Items[^1].Id);
        _page = 0;
    }

    private bool Compatible(PlacedBuilding b, Gear kind) =>
        Equipment.FitsSite(_config, b.Kind, kind) && !Kit.On(b.Id).Any(i => i.Kind == kind && i.Id != _held);

    private AssignItem? GearPreview()
    {
        if (Held is not { } item) return null;
        if (Stow.HasPoint(_mouse) && item.Site != null) return new(item.Id, null);
        if (Selected is { } selected && Equipment.Eligible(selected.Kind))
            for (int i = 0; i < Kit.Slots(_config, selected); i++)
                if (SlotBox(i).HasPoint(_mouse)) return new(item.Id, selected.Id, i);
        if (!Board.HasPoint(_mouse)) return null;
        var (x, y) = Cursor();
        if (PlacementRuntime.BuildingAt(Run.City.Buildings, x, y) is not { } b) return null;
        int slot = Enumerable.Range(0, Kit.Slots(_config, b)).FirstOrDefault(i => Kit.At(b.Id, i) == null);
        return new(item.Id, b.Id, slot);
    }

    private void Drop()
    {
        if (GearPreview() is { } command) Apply(command);
        else _message = "Choose a highlighted building or an open slot. Right click cancels.";
    }

    private void DrawGear(Proposal? proposal)
    {
        Gear? hover = null;
        Text(Kit.Gifts.Length == 0 ? "FREE PICK    /    CLAIMED" : "CHOOSE ONE FREE", 15, 131, 14, Mint);
        for (int i = 0; i < Kit.Gifts.Length; i++)
        {
            var take = new TakeItem(i, Kit.Gifts[i], true);
            if (Button(Equipment.Spec(take.Expected).Name, 13, 140 + i * 31, 201, 28, () => Buy(take), true, size: 14))
                hover = take.Expected;
        }

        int top = Kit.Gifts.Length == 0 ? 145 : 242;
        Text("SHOP", 14, top + 20, 14, Gold);
        Button($"Reroll  {Equipment.RerollCost}g", 111, top, 103, 27, () => Apply(new RollOffers()), size: 14);
        for (int i = 0; i < Kit.Offers.Length; i++)
        {
            int y = top + 34 + i * 32;
            if (Kit.Offers[i] is not { } offer)
            {
                Center("Sold", 13, y + 20, 201, 13, Muted);
                continue;
            }
            var spec = Equipment.Spec(offer.Kind);
            var take = new TakeItem(i, offer.Kind);
            if (Button($"{spec.Name}  {spec.Price}g", 13, y, 156, 29, () => Buy(take), size: 14))
                hover = offer.Kind;
            if (Button(offer.Held ? "Held" : "Pin", 174, y, 40, 29,
                () => Apply(new HoldOffer(take.Index, offer.Kind)), offer.Held, size: 13)) hover = offer.Kind;
        }

        int bagY = top + 207;
        var inventory = Kit.Items.OrderBy(i => i.Site != null).ThenByDescending(i => i.Id).ToArray();
        int perPage = (645 - bagY - 30) / 28;
        int pages = Math.Max(1, (inventory.Length + perPage - 1) / perPage);
        _page = Math.Clamp(_page, 0, pages - 1);
        Text($"ITEMS    {_page + 1} / {pages}", 14, bagY + 17, 14, Gold);
        Button("‹", 141, bagY - 3, 32, 25, () => _page = (_page + pages - 1) % pages);
        Button("›", 180, bagY - 3, 34, 25, () => _page = (_page + 1) % pages);
        int row = bagY + 30;
        if (inventory.Length == 0) Text("New items go here.", 15, row + 20, 14, Muted);
        foreach (var item in inventory.Skip(_page * perPage).Take(perPage))
        {
            var where = item.Site == null ? "Bag" : "#" + item.Site.Split('-')[^1];
            if (Button("", 13, row, 201, 25, () => Pick(item.Id), _held == item.Id)) hover = item.Kind;
            Text(Equipment.Spec(item.Kind).Name, 21, row + 17, 14, Paper, 144);
            Text(where, 171, row + 17, 13, item.Site == null ? Mint : Gold);
            row += 28;
        }

        Box(973, 64, 307, 589, Ink);
        var target = proposal?.Command is AssignItem { Site: { } id } ? _layout.Buildings[id].Site : Selected;
        if (target != null && Equipment.Eligible(target.Kind))
        {
            var site = target.Id;
            int level = Kit.Level(site);
            Text($"{_config.Buildings[target.Kind].Label}  #{site.Split('-')[^1]}", 992, 98, 21, Accent(target.Kind), 215);
            Text($"Lv {level}", 1213, 98, 16, Gold);
            var slots = Kit.Slots(_config, target);
            int limit = _config.Buildings[target.Kind].UpgradeOf != null || _config.Upgrades.ContainsKey(target.Kind)
                ? Equipment.SlotLimit(_config, target.Kind) : slots;
            Text($"{slots} open   /   {limit} available" + (slots < limit ? "    ·    Advance in Build" : ""), 992, 135, 14, Muted, 270);
            for (int slot = 0; slot < limit; slot++)
            {
                var rect = SlotBox(slot);
                var item = Kit.At(site, slot);
                var y = rect.Position.Y;
                if (slot >= slots)
                {
                    Box(992, y, 270, 32, Ink, Edge);
                    Center("Unlocks at level III", 992, y + 21, 270, 14, Muted);
                    continue;
                }
                bool aim = proposal?.Command is AssignItem a && a.Site == site && a.Slot == slot;
                string name = item == null ? "Empty slot" : Equipment.Spec(item.Kind).Name;
                if (aim && item != null && item.Id != _held && proposal?.State?.City.Kit is { } previewKit)
                    name += previewKit.Items[item.Id - 1].Site == null ? "   › Bag" : "   ⇄";
                if (Button($"{slot + 1}    {name}", 992, y, 232, 32, () =>
                {
                    if (Held != null) Drop();
                    else if (item != null) Pick(item.Id);
                }, aim || item != null && _held == item.Id, size: 14) && item != null && Held == null) hover = item.Kind;
                if (item != null) Button("×", 1229, y, 33, 32, () => Apply(new AssignItem(item.Id, null)));
            }
            Text("One of each kind per site. Transfers are free.", 992, 288, 13, Muted, 270);
        }
        else
        {
            Text("Equipment", 992, 101, 24, Gold);
            Text("Select a building to see its slots.", 993, 139, 15);
            Text("Click or drag an item onto a lit site.", 993, 165, 15, Mint);
            Text("A full site replaces its first item.", 993, 191, 15);
            Text("Or choose a slot to swap directly.", 993, 217, 15);
            Text("Pin keeps a card through rerolls", 993, 254, 15, Muted);
            Text("and future rounds.", 993, 276, 15, Muted);
        }
        if (Held != null)
            Button(Held.Site == null ? "Cancel selection" : "Return to bag", 992, 306, 270, 31, () =>
            {
                if (Held?.Site != null) Drop();
                else _held = null;
            }, true);
        else Button("Build  /  specialize & move", 992, 306, 270, 31, () => TabMode(false));

        var focus = hover ?? Held?.Kind;
        if (focus != null)
        {
            var spec = Equipment.Spec(focus.Value);
            Text(spec.Name, 992, 371, 19, Gold, 270);
            string category = spec.Fits switch
            {
                Fits.Duelist => "Can target troops",
                Fits.Support => "Support buildings",
                Fits.Cavalry => "Mounted troops",
                Fits.Farm => "Farm or Hunter family",
                Fits.Smith => "Smith or Foundry",
                Fits.Ranged => "Ranged, except siege",
                Fits.Melee => "Melee, except siege",
                _ => spec.Fits.ToString()
            };
            string status = target != null && Kit.Has(target.Id, spec.Kind) ? "equipped here"
                : $"{Run.City.Buildings.Count(b => Compatible(b, spec.Kind))} eligible";
            Text($"{category}   ·   {status}", 993, 394, 14, Mint, 270);
            Wrap(spec.Text, 993, 420, 270);
        }
        else
        {
            Text("Build a combination", 992, 371, 19, Gold);
            Wrap("Hover an item for its effect. Pin offers to keep them between rounds. Buy or pick one to highlight eligible sites.", 993, 400, 270);
        }

        if (target != null && Equipment.Eligible(target.Kind))
        {
            var before = _layout.Buildings[target.Id];
            var after = proposal?.Layout?.Buildings[target.Id];
            Text(after == null ? "CURRENT OUTPUT" : "BEFORE    ›    AFTER", 993, 510, 14, Gold);
            int y = 535;
            void Value(string label, Func<BuildingOutput, string> format)
            {
                string a = format(before), b = after == null ? a : format(after);
                Text($"{label}   {a}" + (a != b ? $"  ›  {b}" : ""), 993, y, 14, a == b ? Paper : Mint, 270);
                y += 19;
            }
            var def = _config.Buildings[target.Kind];
            if (def.Spawns is { } troop)
            {
                var unit = _config.Units[troop];
                Value("Wave", b => Production(b.Bonus.Wave, b.WaveSeconds));
                Value("HP / hit", b => $"{b.Bonus.Apply(unit).Hp:0.#} / {b.Damage:0.#}");
                if (unit.AttackBuildings) Value("Structure hit", b =>
                    $"{b.Bonus.BuildingDamage(b.Bonus.Apply(unit)):0.#}");
                Value("Armor / food", b => $"{b.Bonus.Armor} / {b.Consumer!.Consumer.Demand}");
                Value("Reach / speed", b => $"{b.Bonus.Apply(unit).AttackRange} / {b.Bonus.Apply(unit).Speed:0.#}");
                Value("Attack", b => $"{b.Bonus.Apply(unit).Interval:0.##}s");
            }
            else if (def.IsEco)
            {
                Value("Food", b => $"{b.Producer!.Source.Effective:0.#}");
                Value("Radius", b => $"{b.Producer!.Source.Range}");
                Value("Gold", b => $"{b.GoldPulse} / {Wave(b)}");
            }
            else if (def.IsTower)
            {
                Value("Tower", b => $"{b.Damage:0.#} / {Wave(b)}");
                Value("Range", b => $"{def.Range + b.Bonus.Reach}");
            }
            else
            {
                Text(Role(target.Kind, Kit.Level(target.Id) == 3), 993, y, 14, Paper, 270);
                y += 21;
                var links = (proposal?.Layout ?? _layout).Support.Links.Where(l => l.Source == target.Id).ToArray();
                Text($"Targets    {_layout.Support.Links.Where(l => l.Source == target.Id).Select(l => l.Target).Distinct().Count()}   ›   {links.Select(l => l.Target).Distinct().Count()}", 993, y, 14, Mint);
                y += 21;
                foreach (var link in links.Take(3)) { Text($"#{link.Target.Split('-')[^1]}    {BonusText(link)}", 993, y, 14, Paper); y += 21; }
            }
        }
        else Wrap("Level III opens a second slot. Gold dots mark equipped items. Switch to Build for support sources and food routes.", 993, 521, 270);
        if (Held is { } held && Board.HasPoint(_mouse))
            Tag(Equipment.Spec(held.Kind).Name, _mouse + new Vector2(0, -32), Mint);
    }

    private void Wrap(string text, int x, int y, int width)
    {
        var line = "";
        foreach (string word in text.Split(' '))
        {
            if (ThemeDB.FallbackFont.GetStringSize(line + " " + word, fontSize: 15).X > width)
            {
                Text(line, x, y, 15);
                line = "";
                y += 20;
            }
            line = line.Length == 0 ? word : line + " " + word;
        }
        Text(line, x, y, 15);
    }
}
