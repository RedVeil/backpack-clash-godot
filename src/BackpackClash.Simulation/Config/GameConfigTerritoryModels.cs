using System.Collections.Immutable;

namespace BackpackClash.Simulation.Config;

public sealed record TileRange(int Min, int Max);

public sealed record TerrainCompositionGroup(
    ImmutableArray<string> Kinds,
    double? Min,
    double? Max);

public sealed record CompositionConstraints(
    ImmutableDictionary<string, double> Min,
    ImmutableDictionary<string, double> Max,
    ImmutableArray<TerrainCompositionGroup> Groups);

public sealed record TerrainGenerationParams(
    ImmutableDictionary<string, double> Weights,
    double Clustering,
    double? WeightJitter,
    CompositionConstraints? Composition);

public sealed record GroupSizeRange(int Min, int Max);

public sealed record MapClusterTerrainRegion(
    ImmutableDictionary<string, double> Weights,
    double? WeightJitter,
    CompositionConstraints? Composition,
    ImmutableDictionary<string, GroupSizeRange> Groups);

public sealed record FullMapPricingConfig(int BasePrice, int PriceIncreaseInterval, int PriceIncreaseAmount);

public sealed record StartingShapeConfig(
    double MinFillRatio,
    double MaxFillRatio,
    double MaxAspectRatio,
    double MinThickness);

public sealed record StartingBuildableConfig(
    double MinTiles,
    int MinRectWidth,
    int MinRectHeight,
    double? MinFraction);

public sealed record StartingAcceptanceConfig(
    double? MinBuildableFraction,
    double? MinLargestBuildableRectArea,
    int? MinFrontierTiles,
    ImmutableDictionary<string, double>? MaxTerrainFraction);

public sealed record StartingTerritoryConfig(
    StartingShapeConfig Shape,
    StartingBuildableConfig Buildable,
    TerrainGenerationParams Terrain,
    TileRange? TileRange,
    int? TileCount,
    int? MaxAttempts,
    StartingAcceptanceConfig? Acceptance);

public sealed record ParcelRectRequirement(int MinParcelTiles, int Width, int Height);

public sealed record ParcelShapeWeights(
    double? Rectangle,
    double? Elongated,
    double? LShaped,
    double? Stepped);

public sealed record ParcelShapeConfig(
    ParcelShapeWeights Weights,
    double CompactMaxAspect,
    double ElongatedMinAspect,
    double SteppedMinFill);

public sealed record ParcelBuildableConfig(
    double? MinTiles,
    double? MinFraction,
    ImmutableArray<ParcelRectRequirement> Rects);

public sealed record ParcelGenerationConfig(
    int MinTiles,
    int MaxTiles,
    int MaxWidth,
    int MaxHeight,
    ParcelShapeConfig Shape,
    TerrainGenerationParams Terrain,
    ParcelBuildableConfig? Buildable,
    int? MaxAttempts);

public sealed record NeutralTerrainFractionWeights(double Weight, double MinFraction, double MaxFraction);

public sealed record NeutralClusterConfig(double Probability, int MinSize, int MaxSize);

public sealed record NeutralBattlefieldConfig(
    ImmutableArray<string> Regions,
    ImmutableDictionary<string, NeutralTerrainFractionWeights> Terrain,
    NeutralClusterConfig Cluster,
    double MinTraversableFraction,
    int MinRoutes,
    int MaxAttempts);

public sealed record BattlefieldSeparation(int Min, int Max);

public sealed record BattlefieldTerritoryConfig(
    string CombatRules,
    int MaxWidth,
    int MaxHeight,
    int MinHeight,
    BattlefieldSeparation Separation,
    NeutralBattlefieldConfig Neutral);

public sealed record FullMapTerritoryConfig(
    int Width,
    int Height,
    int NeutralWidth,
    string Version,
    int FreeUnlocksPerReward,
    int MaxAttempts,
    FullMapPricingConfig Pricing,
    MapClusterTerrainRegion Land,
    MapClusterTerrainRegion Neutral);