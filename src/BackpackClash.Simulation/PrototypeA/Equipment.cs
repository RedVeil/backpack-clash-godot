using System.Collections.Immutable;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.PrototypeA;

public enum Gear
{
    Plating, Axe, Poison, Explosive, Blade, Shield, Banner, Piercing, Hammer, Scope, Boots,
    Conscription, Elite, Drums, Rapid, Reserves, Alarm, LastStand,
    Armory, Forest, District, Isolation, Reach, Training, Rear,
    Fertilizer, Irrigation, Furnace, Bazaar, Rations, Granary, Tax, Turret, Powder, Lance,
    Office, Kitchen, Architects, Overtime, Spurs, Optics, Paths, Frontier
}

public enum Fits { Military, Duelist, Melee, Ranged, Support, Farm, Smith, Economy, Tower, Siege, Cavalry }

public sealed record ItemSpec(Gear Kind, string Name, Fits Fits, int Price, string Text);
public sealed record Item(int Id, Gear Kind, string? Site = null, int Slot = 0);
public sealed record Offer(Gear Kind, bool Held = false);
public sealed record SiteLevel(string Id, int Level);

public static class Equipment
{
    public const int RerollCost = 5;
    public static readonly ImmutableArray<ItemSpec> Catalogue =
    [
        new(Gear.Plating, "Heavy Plating", Fits.Military, 13, "+32 armor. Move 20% slower."),
        new(Gear.Axe, "Berserker Axe", Fits.Melee, 12, "Attack 65% faster below half HP."),
        new(Gear.Poison, "Poisoned Steel", Fits.Duelist, 15, "Unit hits add 2 poison DPS for 3s. Up to 3 stacks. Hits refresh duration."),
        new(Gear.Explosive, "Blast Arrows", Fits.Ranged, 17, "Unit hits splash 40% damage to other foes within 1.5 tiles."),
        new(Gear.Blade, "Vampiric Blade", Fits.Melee, 14, "While alive, heal 30% of direct unit damage. No overkill healing."),
        new(Gear.Shield, "Tower Shields", Fits.Military, 12, "Take 45% less ranged and tower damage after armor."),
        new(Gear.Banner, "Phoenix Banner", Fits.Military, 18, "Revive once at 35% HP and clear poison. Lose 10% attack damage."),
        new(Gear.Piercing, "Piercing Bolts", Fits.Ranged, 15, "Unit hits also strike one foe behind the target within 3 tiles for 70%."),
        new(Gear.Hammer, "Breach Hammer", Fits.Melee, 10, "Deal 80% more damage to structures, 10% less to troops."),
        new(Gear.Scope, "Long Sight", Fits.Ranged, 14, "Gain 3 reach and acquisition. Attack interval is 20% longer."),
        new(Gear.Boots, "Courier Boots", Fits.Military, 9, "Move 45% faster with 10% less HP."),
        new(Gear.Conscription, "Conscription", Fits.Military, 17, "Two recruits per wave. Each has 65% HP and deals 65% damage."),
        new(Gear.Elite, "Elite Training", Fits.Military, 16, "60% more HP and 40% more damage. Waves take 35% longer."),
        new(Gear.Drums, "War Drums", Fits.Military, 13, "Triple the wave size. Gather for 2.5 times as long per wave."),
        new(Gear.Rapid, "Rapid Muster", Fits.Military, 11, "Send two extra recruits at battle start if supplied."),
        new(Gear.Reserves, "Reserves", Fits.Military, 14, "One extra recruit every third regular wave."),
        new(Gear.Alarm, "Alarm Bell", Fits.Military, 8, "Double production rate while your Keep is damaged."),
        new(Gear.LastStand, "Last Stand", Fits.Military, 10, "When this site falls, its living troops heal 35% max HP and gain 50% damage."),
        new(Gear.Armory, "Shared Armory", Fits.Military, 12, "Give adjacent military sites half your pre-share armor, up to 20 each."),
        new(Gear.Forest, "Forest Training", Fits.Military, 10, "+6% hit per forest tile touching an edge. Maximum +30%."),
        new(Gear.District, "Military District", Fits.Military, 12, "+12% rate per adjacent military site. Maximum +36%."),
        new(Gear.Isolation, "Lone Watch", Fits.Military, 13, "+30% hit and +20 armor with no adjacent buildings."),
        new(Gear.Reach, "Extended Reach", Fits.Support, 14, "Project support two tiles farther. Drill strips extend forward."),
        new(Gear.Training, "Cross Training", Fits.Military, 13, "+12% hit per different adjacent military family other than your own."),
        new(Gear.Rear, "Rear Guard", Fits.Military, 10, "+2 armor per tile from your front edge. Maximum +32."),
        new(Gear.Fertilizer, "Fertilizer", Fits.Farm, 9, "+1 base food per fertile tile under this Farm, before soil bonuses."),
        new(Gear.Irrigation, "Irrigation", Fits.Farm, 8, "+5 base food if water is within 2 tiles."),
        new(Gear.Furnace, "Industrial Furnace", Fits.Smith, 14, "Smith targets also gain +15% hit."),
        new(Gear.Bazaar, "Local Bazaar", Fits.Economy, 11, "+1 gold per pulse for each different adjacent family. Maximum +3."),
        new(Gear.Rations, "Efficient Rations", Fits.Military, 12, "Use 2 less food, minimum 1."),
        new(Gear.Granary, "Caravan", Fits.Farm, 9, "Deliver food 3 tiles farther. Lose 1 base food."),
        new(Gear.Tax, "Tax Office", Fits.Farm, 10, "Trade 2 base food for +2 gold every pulse."),
        new(Gear.Turret, "Repeater", Fits.Tower, 11, "Tower fires twice as fast for 70% damage per shot."),
        new(Gear.Powder, "Black Powder", Fits.Siege, 12, "Siege deals 75% more structure damage with 25% less HP."),
        new(Gear.Lance, "Shock Lance", Fits.Cavalry, 13, "First direct unit hit deals triple damage.")
    ];

    public static readonly ImmutableArray<ItemSpec> All =
    [
        .. Catalogue,
        new(Gear.Office, "Recruitment Office", Fits.Military, 12, "+10% rate per adjacent economic site, up to 30%."),
        new(Gear.Kitchen, "Field Kitchen", Fits.Economy, 14, "Adjacent troop sites use 1 less food. Max 2 from kitchens."),
        new(Gear.Architects, "Master Plans", Fits.Military, 13, "+10 armor per building level. At III also gain +15% hit."),
        new(Gear.Overtime, "Overtime", Fits.Farm, 11, "+65% gold rate. Lose 3 base food."),
        new(Gear.Spurs, "Rider Spurs", Fits.Cavalry, 12, "+25% speed. +12% hit per adjacent food site, up to two."),
        new(Gear.Optics, "Survey Lens", Fits.Tower, 12, "+4 tower range. Fire at 85% rate."),
        new(Gear.Paths, "Marching Orders", Fits.Support, 10, "Adjacent troops move 20% faster. Maximum +40% from orders."),
        new(Gear.Frontier, "Frontier Pay", Fits.Military, 11, "+4% hit per acquired sector up to +24%.")
    ];

    public static ItemSpec Spec(Gear kind) => All[(int)kind];
    public static bool Eligible(string kind) => kind != "keep" && !Armies.Wall(kind);
    public static int LevelPrice(int level) => level == 1 ? 12 : 20;
    // Avoid selling an empty level that can never be used under the one-of-each rule.
    public static int SlotLimit(GameConfigRoot config, string kind) =>
        (config.IsArmies ? All : Catalogue).Where(item => FitsSite(config, kind, item.Kind)).Take(config.IsArmies ? 2 : 3).Count();

    public static bool FitsSite(GameConfigRoot config, string kind, Gear gear)
    {
        if (!Eligible(kind) || !config.IsArmies && (int)gear >= Catalogue.Length) return false;
        var b = config.Buildings[kind];
        var unit = b.Spawns == null ? null : config.Units[b.Spawns];
        var family = b.UpgradeOf ?? b.Id;
        return Spec(gear).Fits switch
        {
            Fits.Military => b.IsMilitary,
            Fits.Duelist => unit?.TargetsUnits == true,
            Fits.Melee => unit is { AttackKind: UnitAttackKind.Melee, Role: not UnitRoleKind.Siege },
            Fits.Ranged => unit is { AttackKind: UnitAttackKind.Ranged, Role: not UnitRoleKind.Siege },
            Fits.Cavalry => unit != null && Armies.Cavalry(unit.Id),
            Fits.Siege => unit?.Role == UnitRoleKind.Siege,
            Fits.Tower => b.IsTower,
            Fits.Economy => b.IsEco,
            Fits.Farm => family is "farm" or "hunter" or "mushroom",
            Fits.Smith => family is "smithy" or "forge",
            Fits.Support => b.Category == BuildingCategory.Support,
            _ => false
        };
    }
}

// One immutable ledger follows its city through planning, commitment and replay.
// Item identity is local to the city. An item without a site lives in the bag.
public sealed record Loadout(ImmutableArray<Item> Items, ImmutableArray<SiteLevel> Levels,
    ImmutableArray<Offer?> Offers, ImmutableArray<Gear> Gifts, int Round, int Rolls)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Army? Army { get; init; }
    public int Slots(GameConfigRoot config, PlacedBuilding site) => Army == null ? Level(site.Id) :
        Math.Min(Level(site.Id) == 3 ? 2 : 1, Equipment.SlotLimit(config, site.Kind));

    public static readonly Loadout Empty = new([], [], [], [], 0, 0);
    public int Level(string id) => Levels.FirstOrDefault(l => l.Id == id)?.Level ?? 1;
    public Item? At(string site, int slot) => Items.FirstOrDefault(i => i.Site == site && i.Slot == slot);
    public IEnumerable<Item> On(string site) => Items.Where(i => i.Site == site).OrderBy(i => i.Slot);
    public bool Has(string site, Gear kind) => Items.Any(i => i.Site == site && i.Kind == kind);
    public Loadout Release(string site, string? upgrade, GameConfigRoot config) => this with
    {
        Items = [.. Items.Select(i => i.Site == site && (upgrade == null || !Equipment.FitsSite(config, upgrade, i.Kind))
            ? i with { Site = null, Slot = 0 } : i)],
        Levels = upgrade == null ? Levels.RemoveAll(l => l.Id == site) : Army == null ? Levels : Levels.Add(new(site, 2))
    };

    public Loadout Deal(GameConfigRoot config, CityState city, int round, bool reroll = false)
    {
        int rolls = reroll ? Rolls + 1 : 0;
        var rng = new Mulberry32Rng(city.Territory.Map!.Seed).Derive($"items:{round}:{rolls}");
        var offers = new Offer?[5];
        for (int n = 0; n < Offers.Length; n++)
            if (Offers[n] is { Held: true }) offers[n] = Offers[n];
        var excluded = offers.OfType<Offer>().Select(o => o.Kind).ToHashSet();
        if (reroll) excluded.UnionWith(Gifts);
        bool Useful(Gear g) => city.Buildings.Any(b => Equipment.FitsSite(config, b.Kind, g) && !Has(b.Id, g));
        // Seeded permutation. Prefer immediately usable choices but leave room to plan a pivot.
        var roster = Army == null ? null : config.BuildingKindOrder.Where(k => Armies.Allows(Army, config, k)).ToArray();
        var pool = (Army == null ? Equipment.Catalogue : Equipment.All).Select(c => c.Kind)
            .Where(g => !excluded.Contains(g) && (roster == null || roster.Any(k => Equipment.FitsSite(config, k, g))))
            .OrderBy(_ => rng.NextUint32()).ToList();
        Gear Take(bool prefer)
        {
            int idx = prefer ? pool.FindIndex(Useful) : -1;
            if (idx < 0) idx = pool.FindIndex(g => Equipment.Spec(g).Fits is Fits.Military or Fits.Farm);
            if (idx < 0 || !prefer) idx = 0;
            var kind = pool[idx];
            pool.RemoveAt(idx);
            return kind;
        }
        var gifts = reroll ? Gifts : ImmutableArray.Create(Take(true), Take(true), Take(true));
        for (int n = 0; n < offers.Length; n++)
            offers[n] ??= new(Take(n < 4));
        return this with { Offers = [.. offers], Gifts = gifts, Round = round, Rolls = rolls };
    }

    internal void Validate(GameConfigRoot config, CityState city)
    {
        var ids = city.Buildings.ToDictionary(b => b.Id);
        if (Round < 1 || Rolls < 0 || Offers.Length != 5 || Gifts.Length is not (0 or 3) ||
            Levels.Select(l => l.Id).Distinct().Count() != Levels.Length ||
            Levels.Any(l => !ids.TryGetValue(l.Id, out var b) || !Equipment.Eligible(b.Kind) || l.Level is < 2 or > 3))
            throw new SnapshotValidationException("Invalid equipment levels or shop.");
        if (config.IsArmies != (Army != null))
            throw new SnapshotValidationException("Missing or unexpected army.");
        if (Army != null)
        {
            Army.Validate();
            foreach (var b in city.Buildings)
                if (!Armies.Allows(Army, config, b.Kind) || (config.Buildings[b.Kind].UpgradeOf == null) != (Level(b.Id) == 1) ||
                    b.Kind != "keep" && !b.Id.StartsWith(SupportMap.Family(config, b.Kind) + "-", StringComparison.Ordinal))
                    throw new SnapshotValidationException("Invalid branch or level.");
        }
        var kinds = Offers.OfType<Offer>().Select(o => o.Kind).Concat(Gifts).ToArray();
        if (kinds.Any(g => !Enum.IsDefined(g) || !config.IsArmies && (int)g >= Equipment.Catalogue.Length) || kinds.Distinct().Count() != kinds.Length)
            throw new SnapshotValidationException("Invalid item offers.");
        var occupied = new HashSet<(string, int)>();
        var equipped = new HashSet<(string, Gear)>();
        int serial = 0;
        foreach (var item in Items)
        {
            if (item.Id != ++serial || !Enum.IsDefined(item.Kind) || item.Slot < 0 ||
                (item.Site == null ? item.Slot != 0 :
                !ids.TryGetValue(item.Site, out var b) || !Equipment.FitsSite(config, b.Kind, item.Kind) ||
                item.Slot >= Slots(config, b) || !occupied.Add((item.Site, item.Slot)) || !equipped.Add((item.Site, item.Kind))))
                throw new SnapshotValidationException("Invalid item identity, slot or compatibility.");
        }
    }
}
