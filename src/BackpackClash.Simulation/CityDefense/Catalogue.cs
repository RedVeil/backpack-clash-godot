using static BackpackClash.Simulation.CityDefense.Kind;

namespace BackpackClash.Simulation.CityDefense;

public enum Kind { Army, Tower, Economy, Support, Upgrade }

// Times in ticks (10 per second), ranges in hundredths of a road tile.
public record Design(string Key, string Name, Kind Kind, int Cost, string Shape, string Text,
    int Period = 0, int Yield = 0, int Health = 0, int Hit = 0, int Reach = 0, int Speed = 0, int Delay = 10)
{
    public bool Slot => Kind is Army or Tower || Period > 0;
    public bool Fits(Design host) => host.Slot && Key switch
    {
        "merchant" => host.Kind == Economy,
        "engineer" => host.Kind == Tower,
        "veteran" or "officer" or "armor" => host.Kind == Army,
        "fire" => host.Kind == Tower || host.Key is "range" or "siege",
        "ice" or "flask" => host.Kind is Tower or Army,
        _ => false
    };
}

public static class Book
{
    public const int BuildingRoll = 3, UpgradeRoll = 3, Stipend = 14, Budget = 60;
    public static readonly Design Militia = new("guard", "Militia", Army, 0, "x", "Bastion guard", 55, 1, 21, 5, 65, 12);
    public static readonly Design[] All =
    [
        new("barracks","Barracks",Army,9,"xx/xx","Train two infantry.",50,2,36,8,70,14),
        new("range","Archery Range",Army,10,"xxx","Train two archers.",70,2,21,8,290,13,12),
        new("stable","Stables",Army,9,"xx/x.","Train one fast, heavy rider.",80,1,80,16,75,22,9),
        new("camp","War Camp",Army,10,"xxx/.x.","Muster four light infantry.",70,4,19,5,65,15),
        new("siege","Siege Workshop",Army,11,"xxx/xxx","Requires a Mine next door. Triple damage to forts.",150,1,100,21,340,9,16),
        new("watch","Watchtower",Tower,6,"x","Rapid single shots.",6,Hit:5,Reach:330),
        new("cannon","Cannon",Tower,8,"xx","Hit the toughest target.",23,Hit:32,Reach:360),
        new("mortar","Mortar",Tower,9,"xx/x.","Blast a cluster within 1.2 tiles.",26,Hit:15,Reach:430),
        new("frost","Frost Tower",Tower,6,"x","Halve movement for 2 seconds.",9,Hit:6,Reach:315),
        new("poison","Poison Tower",Tower,7,"xx","Poison for 4 damage per second for 3 seconds.",10,Hit:9,Reach:390),
        new("bolt","Ballista",Tower,9,"xxx","Pierce up to three enemies in a line.",16,Hit:13,Reach:480),
        new("market","Market",Economy,8,"xx/x.","Produce gold for score and a small purse bonus.",60,3),
        new("farm","Farm",Economy,6,"xx","Produce food for score.",50,5),
        new("mine","Mine",Economy,7,"xx","Produce stone and power adjacent Siege Workshops.",60,4),
        new("mill","Mill",Support,4,"x","Adjacent Farms produce 3 more food per cycle."),
        new("work","Workshop",Support,5,"xx","Adjacent producers make 2 more goods per cycle."),
        new("drum","War Drums",Support,5,"x","Adjacent recruitment takes 1 second less."),
        new("smith","Blacksmith",Support,5,"xx","Adjacent recruits gain 2 armor."),
        new("rack","Weapons Rack",Support,5,"x","Adjacent recruits deal 2 more damage."),
        new("yard","Training Ground",Support,5,"xx","Recruits in front of the arrow gain 12 health and 2 damage."),
        new("bell","Bell",Support,4,"x","Adjacent towers fire 0.2 seconds sooner."),
        new("banner","Banner",Support,4,"x","Adjacent recruits gain 10 health."),
        new("veteran","Veteran",Upgrade,4,"","Army • Recruits gain 18 health."),
        new("officer","Officer",Upgrade,5,"","Army • Recruitment takes 1 second less."),
        new("engineer","Engineer",Upgrade,4,"","Tower • Extend range by 1.5 tiles."),
        new("merchant","Merchant",Upgrade,4,"","Producer • Make 3 more goods per cycle."),
        new("flask","Poison Flask",Upgrade,4,"","Army or tower • Poison for 4 damage/s for 3s."),
        new("fire","Fire Arrows",Upgrade,4,"","Archers, siege or tower • Burn for 6 damage/s for 2s."),
        new("ice","Ice Crystal",Upgrade,3,"","Army or tower • Halve movement for 2 seconds."),
        new("armor","Heavy Armor",Upgrade,4,"","Army • Recruits gain 3 armor.")
    ];
    public static readonly Dictionary<string, Design> ByKey = All.ToDictionary(d => d.Key);
}
