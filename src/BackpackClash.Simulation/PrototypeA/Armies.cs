using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.PrototypeA;

public enum Race { Humans, Orks, Dwarves }
public enum Commander { Marshal, Merchant, Castellan, Beastmaster, Warlord, Horde, Forge, Engineer, Mountain }

public sealed record Army(Race Race, Commander Commander)
{
    public void Validate()
    {
        if (!Enum.IsDefined(Commander) || !Enum.IsDefined(Race) || Armies.Leader(Commander).Race != Race)
            throw new InvalidDataException("Commander does not lead this race.");
    }

    public static Army Resolve(uint seed, Race? race = null, Commander? commander = null)
    {
        var rng = new Mulberry32Rng(Mulberry32Rng.FormatSeed(seed)).Derive("opposition-v3");
        var chosen = race ?? (Race)(rng.NextUint32() % 3);
        var army = new Army(chosen, commander ?? Armies.For(chosen)[rng.NextUint32() % 3].Id);
        army.Validate();
        return army;
    }
}

public sealed record Leader(Commander Id, Race Race, string Name, string Perk, string Cost, params string[] Unlocks);

public static class Armies
{
    public static readonly Leader[] Leaders =
    [
        new(Commander.Marshal, Race.Humans, "Marshal", "+9% rate per other troop family within 2 (max 2). Royal Guard holds the line.", "Military branches cost +5g.", "royal"),
        new(Commander.Merchant, Race.Humans, "Merchant Prince", "Houses give Markets +2 gold. Economy branches cost 5g less. Guild Halls earn 4g per 8s.", "New military sites cost +6g.", "guildHall"),
        new(Commander.Castellan, Race.Humans, "Castellan", "Walls and towers have +35% HP. Each within 2 gives troops +14 armor (max 3). Unlocks Bastion.", "Stables cost +12g.", "bastion"),
        new(Commander.Beastmaster, Race.Orks, "Beastmaster", "All troops move 20% faster. Boars hit 12% harder and recruit 16% faster near Hunters (3). Unlocks Tuskgard.", "All recruitment rates ×0.84.", "tusk"),
        new(Commander.Warlord, Race.Orks, "Iron Warlord", "Recruits wear +10 armor. Unlocks Ironclads, Iron Boars and Smiths.", "New military sites cost +5g. Recruitment ×0.85.", "ironOrk", "ironBoar"),
        new(Commander.Horde, Race.Orks, "Horde Lord", "War Huts cost 6g less and recruit 30% faster. Unlocks three-body Warbands.", "Troops lose 16% HP. Military III costs +10g.", "warband"),
        new(Commander.Forge, Race.Dwarves, "Forge King", "Foundries add 12 more armor. Military III costs 12g less. Unlocks Kingsguard.", "New military sites cost +6g.", "kingsguard"),
        new(Commander.Engineer, Race.Dwarves, "Master Engineer", "Engineering recruits 20% faster, another +25% rate near a Foundry (3). Unlocks Steam Tank.", "Clan Hall recruitment ×0.8.", "steam"),
        new(Commander.Mountain, Race.Dwarves, "Mountain Lord", "Mines earn +1g near deposits. Defenses gain 30% HP near deposits (2). Unlocks Mountain Fort.", "Mobile recruitment ×0.9.", "fort")
    ];
    public static Leader Leader(Commander id) => Leaders[(int)id];
    public static Leader[] For(Race race) => Leaders.Where(x => x.Race == race).ToArray();
    public static Leader? Exclusive(string kind) => Leaders.FirstOrDefault(x => x.Unlocks.Contains(kind));
    public static string[] Cards(Army army) => army.Race switch
    {
        Race.Humans => ["farm","market","house","barracks","archery","stables","workshop","smithy","academy",
            "temple","infirmary","signal","lookout","quarry","toll","tower","magicTower","wall"],
        Race.Orks => ["hunter","scrap","hut","pens","throwers","yard","drum","shaman","pit",
            .. army.Commander == Commander.Warlord ? new[]{"smithy"} : Array.Empty<string>(), "watch","fence"],
        _ => ["mushroom","mine","hall","rifle","engine","forge","smithy","quarry","lookout","guild","guardTower","cannonTower","stoneWall"]
    };

    public static bool Allows(Army army, GameConfigRoot config, string kind) =>
        kind == "keep" || Cards(army).Contains(SupportMap.Family(config, kind)) &&
        (Exclusive(kind) is not { } leader || leader.Id == army.Commander);

    public static double Price(GameConfigRoot config, CityState city, string kind)
    {
        var spec = config.Buildings[kind];
        var commander = city.Kit?.Army?.Commander;
        if (!spec.IsMilitary) return spec.Cost;
        return spec.Cost + (commander switch
        {
            Commander.Merchant or Commander.Forge => 6, Commander.Warlord => 5,
            Commander.Horde when kind == "hut" => -6, Commander.Castellan when kind == "stables" => 12,
            _ => 0
        });
    }

    public static IReadOnlyList<Sim.UpgradeOption> Options(GameConfigRoot config, CityState city, string kind)
    {
        var options = BuildingUpgrade.UpgradeOptions(config, kind);
        if (city.Kit?.Army is not { } army) return options;
        var spec = config.Buildings[kind];
        int delta = army.Commander switch
        {
            Commander.Marshal when spec.IsMilitary => 5,
            Commander.Merchant when spec.IsEco => -5,
            _ => 0
        };
        return options.Where(o => Allows(army, config, o.Into)).Select(o => o with { Cost = o.Cost + delta }).ToList();
    }

    public static int AdvanceCost(BuildingDefinition b, Commander leader) =>
        b.IsMilitary ? leader switch { Commander.Forge => 20, Commander.Horde => 42, _ => 32 } :
        b.IsTower ? 25 : b.IsEco ? 22 : 17;

    public static string AdvanceText(BuildingDefinition b) => b.IsMilitary ? "+30% HP, +22% hit, +10% rate" :
        b.IsTower ? "+30% hit, +15% rate" : b.IsEco ? "+20% rate, +2 food if a producer" :
        "+1 radius, " + (b.Id switch
        {
            "armoury" => "+10 armor",
            "weaponsmith" => "+10 armor, +10% hit",
            "engineeringWorkshop" => "+10 armor, +10% rate",
            "hospital" or "warShrine" => "+2 food",
            "sanctuary" => "+2 food, +10% rate",
            "rage" => "+10% hit",
            _ => "+10% rate"
        });

    public static bool Cavalry(string id) => id is "lightCav" or "heavyCav" or "horseArcher" or "pens" or "wolf" or "javBoar" or "tusk" or "ironBoar";
    public static bool Heavy(string id) => id is "heavyCav" or "ironOrk" or "ironBoar" or "royal" or "tusk" or "shieldbearer" or "kingsguard" or "steam" or "ram" or "crusher";
    public static bool Breaker(string id) => id is "hammerer" or "brute" or "marksman";
    public static BuildingDefinition EffectiveBuilding(GameConfigRoot config, CityState city, PlacedBuilding site)
    {
        var b = config.Buildings[site.Kind];
        if (b.Category != BuildingCategory.Defense) return b;
        return city.Kit?.Army?.Commander switch
        {
            Commander.Castellan => b with { Hp = Math.Round(b.Hp * 1.35) },
            Commander.Mountain when SupportMap.Deposits(config, site, city.Territory.Map!) > 0 =>
                b with { Hp = Math.Round(b.Hp * 1.3) },
            _ => b
        };
    }

    public static bool Wall(string id) => id is "wall" or "stoneWall" or "fence";
}
