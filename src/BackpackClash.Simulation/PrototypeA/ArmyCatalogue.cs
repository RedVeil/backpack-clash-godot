using System.Text.Json.Nodes;
using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.PrototypeA;

/// <summary>One validated and fingerprinted catalogue for both sides of any A3 matchup.</summary>
public static class ArmyCatalogue
{
    public const string Version = "backpack-clash:armies-v3";

    public const string SnapshotVersion = "backpack-clash:snapshots-v4";

    public static GameConfigRoot LoadSnapshotRules(string root)
    {
        var body = JsonNode.Parse(Load(root).Body.GetRawText())!;
        body["territory"]!["battlefield"]!["combatRules"] = SnapshotVersion;
        body["lossesToEnd"] = 3;
        body["scarYield"] = 1;
        foreach (var site in body["buildings"]!.AsObject()) site.Value!["scars"] = false;
        return ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
    }

    public static GameConfigRoot Load(string root)
    {
        var body = JsonNode.Parse(ClashRules.LoadBuildcraft(root).Body.GetRawText())!;
        body["territory"]!["battlefield"]!["combatRules"] = Version;
        var sites = body["buildings"]!;
        var units = body["units"]!;
        var upgrades = body["upgrades"]!;
        var economy = body["economy"]!;
        JsonNode Site(string id, string label, string template, int price, int hp, string? parent = null)
        {
            var b = sites[template]!.DeepClone().AsObject();
            sites[id] = b;
            b["label"] = label;
            b["hp"] = hp;
            b["cost"] = parent == null ? price : 0;
            if (parent != null)
            {
                b.Remove("base");
                b["upgradeOf"] = parent;
                upgrades[parent] ??= new JsonArray();
                upgrades[parent]!.AsArray().Add(new JsonObject { ["into"] = id, ["cost"] = price });
            }
            return b;
        }

        void Troop(string id, string site, string template, int price, string troop, string model,
            int hp, int damage, double attack, double speed, double cycle, int food, string? parent = null,
            int count = 1, int? range = null)
        {
            var b = Site(id, site, template, price, template == "archery" ? 205 : 235, parent);
            b["spawns"] = id;
            b["spawnCount"] = count;
            b["interval"] = cycle;
            economy["demands"]![id] = food;
            var u = units[model]!.DeepClone();
            units[id] = u;
            u["label"] = troop;
            u["hp"] = hp;
            u["damage"] = damage;
            u["interval"] = attack;
            u["speed"] = speed;
            if (range != null)
            {
                u["attackRange"] = range.Value;
                u["acquisitionRange"] = range.Value + 4;
            }
        }

        void Economy(string id, string label, int price, int food, int reach, int gold, double seconds, string? parent = null)
        {
            var b = Site(id, label, "farm", price, 160, parent);
            b["goldPulse"] = gold;
            b["interval"] = seconds;
            economy["producers"]![id] = new JsonObject { ["capacity"] = food, ["range"] = reach };
        }

        void Tower(string id, string label, int price, int hp, int range, int hit, double interval, string? parent = null)
        {
            var b = Site(id, label, "tower", price, hp, parent);
            b["range"] = range;
            b["damage"] = hit;
            b["interval"] = interval;
        }

        // Human extensions. Retain the A2 choices, including the free corner on ranges.
        var house = Site("house", "House", "academy", 13, 135);
        house["h"] = 2;
        Troop("royal","Royal Guard","barracks",24,"Royal Guard","guard",90,12,1.1,4.4,3.55,5,"barracks");
        Economy("guildHall","Guild Hall",19,3,4,4,8,"market");
        Tower("bastion","Bastion",22,445,12,22,1.15,"tower");
        economy["demands"]!["heavyCavalry"] = 7;
        economy["demands"]!["skirmishers"] = 3;

        Economy("hunter","Hunter Camp",13,5,4,1,14);
        Economy("trapper","Trappers",15,8,4,1,11,"hunter");
        Economy("forager","Trail Runners",15,6,7,1,14,"hunter");
        Economy("scrap","Scrap Market",18,1,3,2,11);
        Economy("salvage","Salvagers",15,1,3,3,9,"scrap");
        Economy("mess","Camp Kitchen",14,5,5,2,12,"scrap");
        Troop("hut","War Hut","barracks",24,"Ork Boy","guard",43,10,.95,5.5,2.55,4);
        Troop("raiders","Raiders","barracks",17,"Raider","raider",38,10,.8,6.6,2.25,4,"hut");
        Troop("brute","Brutes","barracks",22,"Brute","guard",75,16,1.25,4.6,3.2,5,"hut");
        Troop("mob","Mob","barracks",17,"Scrapper","guard",31,7,.9,5.8,3.2,5,"hut",2);
        Troop("warband","Warband","barracks",19,"Swarm Boy","guard",29,7,.85,5.7,4.45,6,"hut",3);
        Troop("ironOrk","Ironclads","barracks",23,"Ironclad","guard",86,14,1.1,4.5,3.8,6,"hut");
        Troop("pens","Beast Pens","stables",29,"Boar Rider","lightCav",55,11,1,7.6,3,5);
        Troop("wolf","Wild Riders","stables",19,"Wild Rider","lightCav",47,10,.85,8.5,2.55,5,"pens");
        Troop("javBoar","Spear Riders","stables",20,"Spear Rider","horseArcher",42,10,1,7.2,3.5,5,"pens",range:4);
        Troop("tusk","Tuskgard","stables",24,"Tuskgard","heavyCav",76,13,1.1,7.6,3.95,6,"pens");
        Troop("ironBoar","Iron Boars","stables",24,"Iron Boar","heavyCav",95,15,1.15,6.3,4.2,6,"pens");
        // The base Pen and its rider share an id in different catalogue sections.
        Troop("throwers","Thrower Camp","archery",25,"Thrower","archer",33,8,1,5.4,2.9,4,range:4);
        Troop("hooks","Boar Hooks","archery",18,"Hook Hunter","pikeman",51,12,1,5,2.9,4,"throwers");
        Troop("sling","Slingers","archery",18,"Slinger","archer",28,7,.85,5.8,2.75,4,"throwers",range:6);
        Troop("yard","Siege Yard","workshop",28,"Log Ram","ram",149,23,1.8,4,4.7,5);
        Troop("crusher","Skull Crusher","workshop",21,"Crusher","ram",205,30,2,3.8,4.9,6,"yard");
        Troop("lobber","Rock Lobber","workshop",21,"Lobber","ballista",56,24,2.1,3.7,6,5,"yard",range:10);
        Site("drum","War Drums","academy",17,140);
        Site("march","Marching Band","academy",13,170,"drum");
        Site("rage","Rage Totem","academy",13,170,"drum");
        Site("pit","Fighting Pit","academy",15,155);
        Site("shaman","Shaman Hut","academy",19,145);
        Site("fence","Barricade","wall",3,135);
        Tower("watch","Watchtower",20,190,8,10,1.2);
        Tower("spike","Spike Tower",15,240,6,22,1.4,"watch");
        Tower("sentry","Sentry",15,185,11,10,1,"watch");

        Economy("mushroom","Mushroom Farm",17,7,4,1,13);
        Economy("cellar","Deep Cellar",18,11,4,1,12,"mushroom");
        Economy("tunnel","Tunnel Network",18,8,7,1,10,"mushroom");
        Economy("mine","Mine",23,0,0,1,11);
        Economy("vein","Deep Shaft",17,0,0,3,10,"mine");
        Economy("silo","Mine Canteen",17,4,4,2,11,"mine");
        Troop("hall","Clan Hall","barracks",33,"Clansman","guard",76,13,1.1,4.1,3.7,5);
        Troop("axes","Axeguards","barracks",22,"Axeguard","guard",76,16,.95,4.4,3.6,5,"hall");
        Troop("shieldbearer","Shieldbearers","barracks",21,"Shieldbearer","pikeman",102,10,1.25,3.7,3.95,6,"hall");
        Troop("hammerer","Hammerers","barracks",22,"Hammerer","guard",82,20,1.3,4,3.85,5,"hall");
        Troop("kingsguard","Kingsguard","barracks",25,"Kingsguard","guard",117,16,1.2,3.9,4.45,7,"hall");
        Troop("rifle","Rifle Range","archery",35,"Rifleman","crossbow",48,15,1.45,4,4,5);
        Troop("marksman","Marksmen","archery",22,"Marksman","longbow",42,22,1.8,3.8,4.5,5,"rifle",range:10);
        Troop("gunner","Scatterguns","archery",21,"Gunner","archer",57,10,.85,4,3.6,5,"rifle",range:5);
        Troop("engine","Engineering","workshop",37,"Field Gun","ballista",76,30,2.4,3,6.1,6,range:11);
        Troop("siegeGun","Siege Battery","workshop",23,"Bombard","catapult",84,44,2.5,2.9,6.9,7,"engine",range:15);
        Troop("organ","Organ Guns","workshop",23,"Organ Gun","ballista",73,17,1.3,3.2,5.8,6,"engine",range:9);
        Troop("steam","Steam Tanks","workshop",27,"Steam Tank","ballista",161,23,1.75,3.7,6.7,7,"engine",range:5);
        Site("forge","Foundry","academy",19,210);
        Site("kiln","Blast Furnace","academy",15,230,"forge");
        Site("steel","Steelworks","academy",15,230,"forge");
        Site("guild","Engineer Guild","academy",18,195);
        Site("stoneWall","Reinforced Wall","wall",6,340);
        Tower("guardTower","Guard Tower",29,345,11,15,1.15);
        Tower("sniper","Sharpshooters",20,315,14,24,1.6,"guardTower");
        Tower("garrison","Garrison",20,410,9,12,.7,"guardTower");
        Tower("fort","Mountain Fort",24,505,13,25,1.4,"guardTower");
        Tower("cannonTower","Cannon Tower",35,330,12,32,2);
        Tower("howitzer","Howitzer",21,325,16,38,2.1,"cannonTower");
        Tower("revolver","Rotary Cannon",21,350,10,16,.85,"cannonTower");
        return ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
    }
}
