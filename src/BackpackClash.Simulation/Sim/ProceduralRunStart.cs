using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Territory;
using BackpackClash.Simulation.Territory.Generate;

namespace BackpackClash.Simulation.Sim;

public sealed record ProceduralRunStartCity(
    TerritoryState Territory,
    IReadOnlyList<PlacedFootprintCells> Buildings,
    double StartGold);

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
        var territory = generated.Territory;
        var keep = PlaceHeadquarters(territory, config, prepared)
                   ?? throw new InvalidOperationException("The generated territory has no place where the headquarters fits.");
        return new ProceduralRunStartCity(territory, [keep], config.StartGold);
    }

    public static PlacedFootprintCells? PlaceHeadquarters(
        TerritoryState territory,
        GameConfigRoot config,
        PreparedProceduralTerritory prepared)
    {
        var map = territory.Map ?? throw new InvalidOperationException("Headquarters placement needs a full map.");
        var owned = TerritoryParcelGeometry.OwnedTiles(territory);
        if (owned.Count == 0) return null;
        var rect = TerritoryGeometry.BoundingRect(owned.Select(t => new Coord(t.X, t.Y)).ToList());
        if (rect is null) return null;
        var shape = config.Buildings[ConfigVersion.HeadquartersKind].Footprint;
        var centreX2 = 2 * rect.Value.X + rect.Value.W;
        var centreY2 = 2 * rect.Value.Y + rect.Value.H;
        IReadOnlyList<FootprintCell>? bestCells = null;
        var bestScore = 0;
        var bestX = 0;
        var bestY = 0;
        foreach (var rot in FootprintGeometry.DistinctRotations(shape))
        {
            var turned = FootprintGeometry.RotateFootprint(shape, rot);
            for (var y = rect.Value.Y; y + turned.H <= rect.Value.Y + rect.Value.H; y++)
            {
                for (var x = rect.Value.X; x + turned.W <= rect.Value.X + rect.Value.W; x++)
                {
                    var cells = BuildingPlacement.CellsFor(shape, x, y, rot);
                    var block = ProceduralPlacement.FootprintIssue(
                        [], cells, territory, ConfigVersion.HeadquartersKind, prepared, config);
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
                                 || (score == bestScore && (y < bestY || (y == bestY && x < bestX)));
                    if (!better) continue;
                    bestCells = cells;
                    bestScore = score;
                    bestX = x;
                    bestY = y;
                }
            }
        }
        return bestCells is null ? null : new PlacedFootprintCells("keep-1", bestCells);
    }
}