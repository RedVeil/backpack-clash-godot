using System.Text.Json.Serialization;
using static BackpackClash.Simulation.Kingdoms.Category;
using static BackpackClash.Simulation.Kingdoms.Pattern;
using static BackpackClash.Simulation.Kingdoms.Bonus;

namespace BackpackClash.Simulation.Kingdoms;

public enum Chief { General, Architect, Merchant, Castellan, Alchemist, Perfectionist }
public enum Category { Army, Defense, Economy, Support, Overlay }
public enum Pattern
{
    Adjacent, Diagonal, Around, Row, Column, Forward, Ray, Radius, TwoAhead,
    Empty, Filled, Diverse, Twin, Boundary, Corner, Center, Depth, Alone, Enclosed, Lane, Crafted, Linked, Socket
}
public enum Bonus { Recruit, Power, Health, Armor, Speed, Haste, Reach, Profit, Food, Supply, Capacity, Boost, First, Third, Rally }
public record Aura(Pattern Pattern, string Target, Bonus Stat, int Value);
public record Body(int Hp, int Hit, int Range, int Speed, int Delay, int Armor, string Skill);
public record Definition(string Id, string Name, Category Kind, string Shape, int Price, int Rarity,
    string Description, double Rate = 0, int Demand = 0, Body? Body = null, int Gold = 0, int Food = 0,
    Aura? Aura = null, string Fits = "", int Copies = 1, bool Crafted = false)
{
    [JsonIgnore] public string Role => Body?.Skill ?? "";
}
public record Recipe(string Primary, string Other, string Result);

public static class Catalogue
{
    public static readonly string[] Tradeoffs = [
        "+25% recruits | Defenses cost 25% more",
        "+2 cells per expansion | Physical items cost 15% more",
        "+25% economic gold | Start with 4 fewer cells",
        "+35% defense HP and hit | 15% fewer recruits",
        "+1 socket per site | Overlays cost 40% more",
        "+50% keyword strength | 15% lower base output"
    ];
    public static readonly string[][] Kits = [
        ["barracks","farm","house","watch"], ["hut","lodge","drums","watch"], ["clan","mushroom","smith","watch"]
    ];
    public static readonly Dictionary<string, Definition> All = [];
    public static readonly List<Recipe> Recipes = [];
    public static readonly Dictionary<Category, Definition[]> Pools;
    public const string L = "x./x./xx", T = "xxx/.x.", S = ".xx/xx.", Z = "xx./.xx", Box = "xx/xx",
        El = "x./xx", Cross = ".x./xxx/.x.", U = "x.x/xxx", Big = "xxx/xxx";
    static Catalogue()
    {
        void Add(Definition d, string recipe = "")
        {
            All.Add(d.Id, d with { Crafted = recipe != "" });
            if (recipe != "") Recipes.Add(new(recipe.Split(' ')[0], recipe.Split(' ')[1], d.Id));
        }
        void Troop(string id, string name, string shape, int cost, double rate, int food, string unit,
            int hp, int hit, int range, int speed, int delay, int armor, string skill = "", string recipe = "", int tier = 1) =>
            Add(new(id, name, Army, shape, cost, tier,
                FormattableString.Invariant($"{unit} · {rate:0.##}/wave · {food} food"), rate, food,
                new(hp, hit, range, speed, delay, armor, skill)), recipe);
        // Speeds are tenths of a field unit per second. Intervals are ticks.
        Troop("barracks", "Barracks", Box, 18, 2, 2, "Infantry", 74, 15, 2, 21, 10, 8);
        Troop("spears", "Spear Camp", "xxx", 15, 1.6, 2, "Spears", 68, 13, 3, 20, 10, 4, "pike");
        Troop("archery", "Archery Range", T, 19, 1.6, 2, "Bows", 43, 13, 9, 22, 12, 0);
        Troop("stables", "Stables", U, 22, 1, 3, "Riders", 114, 24, 2, 36, 11, 15, "horse", "", 2);
        Troop("siege", "Siege Workshop", Big, 24, 1.0 / 3, 2, "Trebuchets", 115, 48, 13, 15, 21, 15, "siege", "", 2);
        Troop("merc", "Free Company", El, 23, 1.35, 1, "Duelists", 90, 17, 2, 25, 9, 8, "drain", "", 2);
        Troop("hut", "War Hut", S, 18, 3, 2, "Raiders", 45, 10, 2, 24, 10, 0);
        Troop("shield", "Shield Hall", L, 16, 1.25, 2, "Guards", 125, 11, 2, 18, 11, 32);
        Troop("rifle", "Rifle Range", Z, 21, 1, 2, "Rifles", 53, 43, 11, 19, 19, 0, "breaker", "", 2);
        Troop("beast", "Beast Pens", Cross, 24, .5, 2, "War boars", 198, 40, 2, 39, 10, 25, "horse", "", 2);
        Troop("temple", "Temple", El, 17, 1, 1, "Healers", 54, 14, 7, 20, 12, 0, "heal", "", 2);
        Troop("clan", "Clan Hall", Box, 18, 1.5, 2, "Axemen", 93, 18, 2, 19, 11, 20);
        Troop("sling", "Slingers", "xx", 13, 1.2, 1, "Skirmishers", 38, 9, 7, 26, 9, 0);
        Troop("fire", "Fire Lodge", S, 25, .8, 2, "Pyromancers", 51, 24, 8, 19, 14, 0, "blast", "", 3);
        Troop("ram", "Ram Yard", "xxx", 16, .65, 2, "Rams", 144, 18, 2, 17, 13, 22, "siege");
        Troop("pikes", "Pikemen Camp", T, 33, 2.7, 3, "Pikemen", 88, 18, 4, 20, 10, 9, "pike", "barracks spears");
        Troop("heavy", "Iron Barracks", Box, 34, 2, 2, "Heavy infantry", 114, 20, 2, 20, 10, 37, "", "barracks smith");
        Troop("band", "Warband", Z, 34, 4, 3, "Horde", 53, 12, 2, 26, 9, 2, "", "barracks drums");
        Troop("crossbow", "Crossbow Range", L, 35, 2, 2, "Crossbows", 60, 26, 10, 20, 14, 6, "breaker", "archery engineer");
        Troop("mounted", "Mounted Archers", U, 41, 1.7, 3, "Horse bows", 91, 19, 9, 35, 10, 10, "horse", "stables archery");
        Troop("artillery", "Grand Artillery", Big, 42, .65, 3, "Bombards", 145, 56, 15, 16, 19, 22, "siege", "siege arsenal");
        Troop("phalanx", "Phalanx", U, 49, 3, 3, "Phalanx", 123, 21, 4, 19, 10, 34, "pike", "pikes shield");
        Troop("paladin", "Paladin Order", Cross, 51, 2, 3, "Paladins", 152, 26, 2, 25, 10, 36, "drain", "heavy temple");
        Troop("marks", "Sharpshooters", "xxx", 56, 1.75, 2, "Marksmen", 78, 59, 14, 22, 16, 8, "breaker", "crossbow rifle");
        Troop("wolf", "Wolf Pack", S, 42, 3, 3, "Wolf riders", 77, 16, 2, 37, 9, 6, "horse", "hut beast");
        Troop("steam", "Steam Foundry", Big, 34, .85, 3, "Steam tanks", 192, 29, 6, 18, 14, 35, "siege", "clan ram");

        void Fort(string id, string name, string shape, int cost, int hp, int hit, int range, int delay,
            string skill, string text, int copies = 1, string recipe = "", int tier = 1) =>
            Add(new(id, name, Defense, shape, cost, tier, text, Body: new(hp, hit, range, 0, delay, 10, skill), Copies: copies), recipe);
        Fort("watch", "Watchtower", "xx", 14, 210, 16, 10, 9, "tower", "Fast arrows");
        Fort("bow", "Archer Tower", El, 17, 220, 12, 11, 5, "tower", "Rapid volleys");
        Fort("cannon", "Cannon Tower", Box, 20, 250, 51, 12, 17, "breaker", "Ignores armor", tier: 2);
        Fort("ballista", "Ballista", T, 21, 205, 36, 14, 16, "pierce", "Pierces a second foe", tier: 2);
        Fort("mortar", "Mortar", S, 23, 180, 35, 13, 22, "blast", "Area bombardment", tier: 2);
        Fort("barricade", "Barricade", "x", 9, 320, 0, 0, 10, "wall", "Destructible roadblock");
        Fort("wall", "Palisades", "xxx", 16, 260, 0, 0, 10, "wall", "Three roadblocks", 3);
        Fort("guard", "Garrison", Box, 19, 230, 21, 12, 10, "guard", "Two local guards each wave");
        Fort("ice", "Frost Trap", "x", 11, 95, 8, 5, 7, "slow", "Halves speed for 2s");
        Fort("spikes", "Spike Pit", "xx", 13, 155, 27, 3, 8, "blast", "Close splash damage");
        Fort("beacon", "War Beacon", El, 15, 190, 9, 8, 9, "beacon", "Bolts and +30% allied hits nearby");
        Fort("gate", "Iron Gate", U, 22, 440, 13, 4, 9, "gate", "Two armed barriers", 2, tier: 3);
        Fort("flame", "Flame Tower", T, 33, 260, 30, 11, 10, "blast", "Burns groups", recipe: "watch fire");
        Fort("bolt", "Siege Tower", L, 30, 295, 41, 14, 13, "pierce", "Long piercing bolts", recipe: "watch engineer");
        Fort("citadel", "Citadel", Cross, 35, 395, 30, 13, 9, "guard", "Two elite guards per wave", recipe: "guard shield");
        Fort("glacier", "Frost Battery", S, 34, 255, 34, 13, 12, "slow", "Chilling shells", 2, "ice mortar");
        Fort("keepwall", "Rampart", U, 38, 580, 22, 6, 10, "gate", "Three armed barriers", 3, "gate wall");

        void Eco(string id, string name, string shape, int cost, int gold, int food, string recipe = "", int tier = 1) =>
            Add(new(id, name, Economy, shape, cost, tier, $"+{gold} gold/round · +{food} food", Gold: gold, Food: food), recipe);
        Eco("farm", "Farm", El, 12, 1, 5);
        Eco("market", "Market", S, 16, 6, 0);
        Eco("house", "House", "xx", 10, 2, 2);
        Eco("treasury", "Treasury", Big, 23, 10, 0, tier: 3);
        Eco("mill", "Mill", "xx", 11, 3, 1);
        Eco("lodge", "Hunting Lodge", El, 12, 2, 4);
        Eco("mine", "Mine", L, 18, 7, 0, tier: 2);
        Eco("post", "Trading Post", "x", 9, 2, 0);
        Eco("grain", "Granary", T, 15, 0, 9);
        Eco("mushroom", "Mushroom Farm", El, 12, 1, 5);
        Eco("plantation", "Plantation", Box, 23, 5, 8, "farm mill");
        Eco("guild", "Trade Guild", T, 25, 10, 1, "market post");
        Eco("estate", "Crown Estate", Cross, 33, 9, 11, "plantation house");

        void Link(string id, string name, string shape, int cost, Pattern pattern, string target, Bonus stat, int amount,
            string recipe = "", int tier = 1) => Add(new(id, name, Support, shape, cost, tier,
                $"{pattern} · {target} +{amount}{Spatial.Unit(stat)} {stat}", Aura: new(pattern, target, stat, amount)), recipe);
        Link("drums", "War Drums", "xx", 12, Adjacent, "Army", Recruit, 25);
        Link("smith", "Blacksmith", "xx", 12, Forward, "Fighters", Armor, 28);
        Link("rack", "Weapon Rack", "x", 9, Ray, "Army", Power, 26);
        Link("banner", "Royal Banner", "xxx", 16, Row, "Army", Power, 18);
        Link("yard", "Training Yard", El, 14, Forward, "Army", Haste, 38);
        Link("chapel", "Monastery", "x", 11, TwoAhead, "Army", Health, 50);
        Link("academy", "Academy", T, 17, Radius, "Army", Haste, 18);
        Link("quarter", "Quartermaster", "xx", 12, Diagonal, "Army", Recruit, 30);
        Link("arsenal", "Arsenal", Z, 18, Around, "Equipped", Power, 36);
        Link("engineer", "Workshop", El, 16, Adjacent, "Defense", Power, 35);
        Link("kitchen", "Field Kitchen", "x", 10, Adjacent, "Army", Supply, 1);
        Link("master", "Stable Master", "xx", 11, Column, "Horse", Speed, 45);
        Link("hq", "Headquarters", L, 19, Column, "Defense", Health, 55);
        Link("cart", "Supply Cart", "xx", 10, Forward, "Economy", Bonus.Food, 3);
        Link("spire", "Monument", Cross, 21, Around, "Any", Boost, 32, tier: 3);
        Link("bell", "Dawn Bell", "x", 11, Diagonal, "Army", First, 1);
        Link("flag", "Rally Flag", "xx", 12, Row, "Army", Rally, 35);
        Link("orders", "Orders", "x", 10, Ray, "Army", Third, 1);
        Link("lens", "Signal Lens", "xx", 13, Forward, "Ranged", Reach, 3);
        Link("vault", "Vault", "xxx", 14, Column, "Economy", Profit, 3);
        Link("plans", "Blueprints", T, 22, Ray, "Defense", Capacity, 1, tier: 3);
        Link("coal", "Coal Depot", "xx", 12, Around, "Siege", Power, 48);
        Link("medic", "Infirmary", El, 14, Row, "Army", Health, 22);
        Link("camp", "Outriders", S, 16, Radius, "Army", Speed, 26);
        Link("shrine", "Shrine", "x", 9, TwoAhead, "Any", Boost, 65);
        Link("college", "War College", T, 31, Radius, "Fighters", Haste, 30, "academy yard");

        void Gear(string id, string name, int price, string fit, string text, int tier = 1) =>
            Add(new(id, name, Overlay, "", price, tier, text, Fits: fit));
        Gear("blood", "Vampirism", 14, "Army", "Heal 30% of direct troop damage");
        Gear("draft", "Conscription", 15, "Army", "×1.7 recruits, ×0.7 HP and hit");
        Gear("elite", "Veteran Training", 14, "Army", "×0.75 recruits, ×1.6 HP, ×1.4 hit");
        Gear("echo", "Echo", 18, "Army", "Double output every third wave", 2);
        Gear("mag", "Magnification", 12, "Area", "Extend spatial pattern by one");
        Gear("mirror", "Reflection", 10, "Directional", "Also project in reverse");
        Gear("clock", "Overclock", 15, "Army", "×1.35 recruits");
        Gear("coin", "Prosperity", 12, "Any", "+4 gold per settlement");
        Gear("reinforce", "Reinforcement", 11, "Defense", "+65% structure and guard HP");
        Gear("amp", "Amplification", 14, "Support", "×1.6 support strength");
        Gear("wild", "Wildcard", 10, "Any", "Counts as all three building roles");
        Gear("plate", "Heavy Plating", 12, "Army", "+32 armor, ×0.8 speed");
        Gear("pierce", "Piercing Bolts", 14, "Ranged", "Also hit one foe behind for 70%");
        Gear("shell", "Blast Shot", 17, "Ranged", "40% splash within 3 units", 2);
        Gear("venom", "Poison", 13, "Attack", "Troop hits poison for 4 DPS over 3s");
        Gear("scope", "Long Sight", 13, "Ranged", "+3 reach, ×0.85 attack speed");
        Gear("axe", "Berserker Axe", 11, "Army", "+65% attack speed under half HP");
        Gear("rapid", "Rapid Fire", 16, "Attack", "×1.4 attack speed");
        Gear("hammer", "Breach Hammer", 12, "Army", "×1.8 structure hits, ×0.9 vs troops");
        Gear("boots", "Courier Boots", 9, "Army", "×1.45 speed, ×0.9 HP");
        Gear("salt", "Salt Stores", 10, "Economy", "+4 food");
        Gear("tax", "Tithe", 13, "Gold", "×1.6 gold output");
        Gear("extra", "Outpost", 20, "Defense", "+1 deployment, up to 5", 3);
        Gear("reserve", "Vanguard", 12, "Army", "+2 recruits on first wave");
        Gear("frost", "Frost Rune", 15, "Attack", "Hits halve speed for 2s", 2);
        Pools = Enum.GetValues<Category>().ToDictionary(k => k, k => All.Values.Where(d => d.Kind == k && !d.Crafted)
            .SelectMany(d => Enumerable.Repeat(d, d.Rarity switch { 1 => 6, 2 => 3, _ => 1 })).ToArray());
    }
}
