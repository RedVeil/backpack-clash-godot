using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Territory;
using BackpackClash.Simulation.Territory.Generate;

namespace BackpackClash.Simulation.Sim;

public sealed record ProceduralRunStartCity(CityState City);

/// <summary>Run bootstrap matching TypeScript <c>createRunWithRules</c> city land + headquarters.</summary>
public static class ProceduralRunStart
{
    public static ProceduralRunStartCity CreateCity(
        GameConfigRoot config,
        PreparedProceduralTerritory prepared,
        string runSeed)
    {
        var generated = FullMapGenerator.GenerateForRunStart(
            prepared.Procedural.FullMap,
            prepared.Starting,
            prepared.BuildableTerrains,
            prepared.Limits,
            runSeed);
        var territory = config.IsBuildcraft ? PrototypeA.SectorLand.Opening(generated.Territory.Map!, config.IsArmies) : generated.Territory;
        var keep = PlaceHeadquarters(territory, config, prepared)
                   ?? throw new InvalidOperationException("The generated territory has no place where the headquarters fits.");
        var city = new CityState(config.StartGold, [keep], 2, territory);
        return new ProceduralRunStartCity(city);
    }

    public static PlacedBuilding? PlaceHeadquarters(
        TerritoryState territory,
        GameConfigRoot config,
        PreparedProceduralTerritory prepared)
    {
        var map = territory.Map ?? throw new InvalidOperationException("Headquarters placement needs a full map.");
        if (config.IsClash) return PrototypeA.ClashRules.Headquarters(map, config);
        var owned = TerritoryParcelGeometry.OwnedTiles(territory);
        if (owned.Count == 0) return null;
        var rect = TerritoryGeometry.BoundingRect(owned.Select(t => new Coord(t.X, t.Y)).ToList());
        if (rect is null) return null;
        var shape = config.Buildings[ConfigVersion.HeadquartersKind].Footprint;
        var centreX2 = 2 * rect.Value.X + rect.Value.W;
        var centreY2 = 2 * rect.Value.Y + rect.Value.H;
        IReadOnlyList<FootprintCell>? bestCells = null;
        var bestScore = 0;
        var bestOriginX = 0;
        var bestOriginY = 0;
        var bestRot = 0;
        foreach (var rot in FootprintGeometry.DistinctRotations(shape))
        {
            var turned = FootprintGeometry.RotateFootprint(shape, rot);
            for (var y = rect.Value.Y; y + turned.H <= rect.Value.Y + rect.Value.H; y++)
            {
                for (var x = rect.Value.X; x + turned.W <= rect.Value.X + rect.Value.W; x++)
                {
                    var cells = BuildingPlacement.CellsFor(shape, x, y, rot);
                    var block = PlacementRuntime.FootprintIssue(
                        [], territory, ConfigVersion.HeadquartersKind, x, y, rot, prepared, config);
                    if (block is not null) continue;
                    if (!cells.All(c =>
                        {
                            var tile = FullMapRuntime.MapTileAt(map, new GridCoord(c.X, c.Y));
                            return tile is { Terrain: "grass" };
                        }))
                        continue;
                    var dx = 2 * x + turned.W - centreX2;
                    var dy = 2 * y + turned.H - centreY2;
                    var score = dx * dx + dy * dy;
                    var better = bestCells is null || score < bestScore
                                 || (score == bestScore && (y < bestOriginY || (y == bestOriginY && x < bestOriginX)));
                    if (!better) continue;
                    bestCells = cells;
                    bestScore = score;
                    bestOriginX = x;
                    bestOriginY = y;
                    bestRot = rot;
                }
            }
        }
        return bestCells is null
            ? null
            : PlacedBuilding.Make(
                config,
                ConfigVersion.HeadquartersKind,
                "keep-1",
                bestOriginX,
                bestOriginY,
                bestRot,
                locked: true);
    }
}