using System.Collections.Immutable;
using System.Text.Json;
using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Config;

public enum UnitRoleKind { Hq, Raid, Assault, Ranged, Siege, AntiCav }

public enum UnitOrderKind { Smash, Rush, Hunt, Loot, Siege }

public enum UnitAttackKind { Melee, Ranged }

public enum BuildingShapeKind { Rect, Cells }

public enum ConstructionRuleKind { Allowed, RequiresClearing, Blocked }

public enum TerritoryModeKind { Legacy, Procedural }

public sealed record KeepOrigin(int X, int Y);

public sealed record ShopConfig(double MoveFeeFraction);

public sealed record CombatConfig(
    double Tick,
    double Duration,
    double BreakCost,
    double SmashBreakCost,
    double AvoidBreakCost,
    int NeutralTiles,
    double UnitSize,
    double EngageRange,
    double RangedEngageRange,
    double MeleeRange,
    int TowerNeutralReach);

public sealed record UpgradeOption(string Into, double Cost);

public sealed record UnitDefinition(
    string Id,
    double Hp,
    double Damage,
    double Interval,
    double Speed,
    UnitRoleKind Role,
    UnitOrderKind Order,
    bool PeelToUnits,
    bool AttackBuildings,
    string Label,
    UnitAttackKind? AttackKind,
    int? AttackRange,
    double? AcquisitionRange)
{
    public bool IsMilitary => AttackKind is not null;
    public bool TargetsUnits => Order == UnitOrderKind.Hunt || PeelToUnits;
}

public sealed record BuildingDefinition(
    string Id,
    string Label,
    double Cost,
    double Hp,
    double Loot,
    bool Scars,
    BuildingShapeKind Shape,
    Footprint Footprint,
    bool? Base,
    string? UpgradeOf,
    string? Spawns,
    double? SpawnCount,
    double? Range,
    double? Damage,
    double? GoldPulse,
    double? Interval,
    double? Upkeep)
{
    public bool IsMilitary => Spawns is not null;
    public bool IsTower => Range is not null && Spawns is null;
    public bool IsEco => GoldPulse is not null;
    public BuildingCategory Category => IsEco ? BuildingCategory.Economy : IsMilitary ? BuildingCategory.Military
        : IsTower || PrototypeA.Armies.Wall(Id) ? BuildingCategory.Defense
        : Id == ConfigVersion.HeadquartersKind ? BuildingCategory.Headquarters : BuildingCategory.Support;
}

public sealed record TerrainMovementRule(bool BlocksMovement, double SpeedModifier);

public sealed record TerrainRangedRule(bool BlocksOutgoing, bool BlocksIncoming, bool BlocksThrough);

public sealed record TerrainClearingRule(bool Clearable, double Cost, string? Becomes);

public sealed record TerrainKindProperties(
    string Kind,
    ConstructionRuleKind Construction,
    TerrainMovementRule Movement,
    TerrainRangedRule Ranged,
    TerrainClearingRule Clearing,
    double FoodBonus);

public sealed record TerritoryLimitsConfig(int MaxWidth, int MaxHeight, int? MinAttachmentTiles);

public sealed record PricingConfig(
    double BaseTilePrice,
    double ExpansionRate,
    ImmutableDictionary<string, double> TerrainModifiers);

public sealed record MarketConfig(int OfferCount, int MaxGenerationAttempts, string Refresh, double? RerollCost);

public sealed record BuildingTerrainRule(ImmutableArray<string> AllowedTerrain);

public sealed record ProceduralTerritoryConfig(
    TerritoryLimitsConfig Limits,
    ImmutableDictionary<string, TerrainKindProperties> Terrain,
    PricingConfig Pricing,
    MarketConfig Market,
    StartingTerritoryConfig Starting,
    ParcelGenerationConfig Parcel,
    BattlefieldTerritoryConfig Battlefield,
    FullMapTerritoryConfig FullMap,
    ImmutableDictionary<string, BuildingTerrainRule> ConstructionRules);

public abstract record TerritoryConfig
{
    public sealed record Legacy() : TerritoryConfig;

    public sealed record Procedural(ProceduralTerritoryConfig Details) : TerritoryConfig;
}

/// <summary>Immutable validated configuration body with typed catalogue and territory views.</summary>
public sealed class GameConfigRoot
{
    public JsonElement Body { get; }
    public ImmutableArray<InfluenceDefinition> Influences { get; }
    public FoodRules? Food { get; }

    public int Grid { get; }
    public double StartGold { get; }
    public double Stipend { get; }
    public double ScarYield { get; }
    public int WinsToEnd { get; }
    public int LossesToEnd { get; }
    public KeepOrigin KeepOrigin { get; }
    public ShopConfig Shop { get; }
    public CombatConfig Fight { get; }
    public ImmutableDictionary<string, BuildingDefinition> Buildings { get; }
    /// <summary>Building ids in config document key order (TypeScript <c>Object.keys(config.buildings)</c>).</summary>
    public ImmutableArray<string> BuildingKindOrder { get; }
    public ImmutableDictionary<string, UnitDefinition> Units { get; }
    public ImmutableDictionary<string, ImmutableArray<UpgradeOption>> Upgrades { get; }
    public TerritoryConfig? Territory { get; }

    internal GameConfigRoot(
        JsonElement body,
        int grid,
        double startGold,
        double stipend,
        double scarYield,
        int winsToEnd,
        int lossesToEnd,
        KeepOrigin keepOrigin,
        ShopConfig shop,
        CombatConfig fight,
        ImmutableArray<string> buildingKindOrder,
        ImmutableDictionary<string, BuildingDefinition> buildings,
        ImmutableDictionary<string, UnitDefinition> units,
        ImmutableDictionary<string, ImmutableArray<UpgradeOption>> upgrades,
        TerritoryConfig? territory)
    {
        Body = body;
        Influences = InfluenceConfig.Read(body, []);
        Food = FoodRules.Read(body, []);
        Grid = grid;
        StartGold = startGold;
        Stipend = stipend;
        ScarYield = scarYield;
        WinsToEnd = winsToEnd;
        LossesToEnd = lossesToEnd;
        KeepOrigin = keepOrigin;
        Shop = shop;
        Fight = fight;
        BuildingKindOrder = buildingKindOrder;
        Buildings = buildings;
        Units = units;
        Upgrades = upgrades;
        Territory = territory;
    }

    public int KeepOriginX => KeepOrigin.X;
    public int KeepOriginY => KeepOrigin.Y;
    public double ShopMoveFeeFraction => Shop.MoveFeeFraction;
    public int FightNeutralTiles => Fight.NeutralTiles;
    public int FightTowerNeutralReach => Fight.TowerNeutralReach;
    public bool IsSnapshotRun => Territory is TerritoryConfig.Procedural p && p.Details.Battlefield.CombatRules == PrototypeA.ArmyCatalogue.SnapshotVersion;
    public bool IsArmies => IsSnapshotRun || Territory is TerritoryConfig.Procedural p && p.Details.Battlefield.CombatRules == PrototypeA.ArmyCatalogue.Version;
    public bool IsBuildcraft => IsArmies || Territory is TerritoryConfig.Procedural p && p.Details.Battlefield.CombatRules == PrototypeA.ClashRules.Buildcraft;
    public bool IsClash => IsBuildcraft || Territory is TerritoryConfig.Procedural p && p.Details.Battlefield.CombatRules == PrototypeA.ClashRules.Version;
    public bool HasTerritory => Territory is not null;
}