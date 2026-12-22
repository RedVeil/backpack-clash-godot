using System.Text;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Influence;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;

namespace BackpackClash.Battlefield;

/// <summary>Preview-only prepared battlefield, mask manager, and simulated destruction state.</summary>
public sealed class BattlefieldPreviewSession
{
    private readonly IReadOnlyList<NavigationBuilding> _navigationBuildings;

    private readonly BuildingInfluence?[] _influence = new BuildingInfluence?[2];

    private readonly FoodAllocation?[] _food = new FoodAllocation?[2];

    public FoodAllocation Food(BattleSide side)
    {
        int s = (int)side;
        var city = OriginalBattle.Cities[s];
        return _food[s] ??= FoodNetwork.ForCity(OriginalBattle.Config, city with
        {
            Buildings = city.Buildings.Where((_, i) => IsBuildingAlive(s, i)).ToArray()
        }).Allocation;
    }

    public BuildingInfluence? Influence(BattleSide side)
    {
        if (OriginalBattle.Config.Influences.IsEmpty) return null;
        int s = (int)side;
        var city = OriginalBattle.Cities[s];
        return _influence[s] ??= BuildingInfluence.ForCity(OriginalBattle.Config, city with
        {
            Buildings = city.Buildings.Where((_, i) => IsBuildingAlive(s, i)).ToArray()
        });
    }

    private BattlefieldPreviewSession(
        PreparedBattle originalBattle,
        NavigationMaskManager maskManager,
        IReadOnlyList<NavigationBuilding> navigationBuildings)
    {
        OriginalBattle = originalBattle;
        MaskManager = maskManager;
        _navigationBuildings = navigationBuildings;
    }

    public PreparedBattle OriginalBattle { get; }
    public NavigationMaskManager MaskManager { get; }
    public AssembledBattlefield Battlefield => OriginalBattle.Battlefield;
    public NavigationMaskLayers Masks => MaskManager.Masks!;

    public int Width => OriginalBattle.Width;
    public int Height => OriginalBattle.Height;

    public static bool TryCreate(
        RunState playerRun,
        bool mirrorMatch,
        out BattlefieldPreviewSession? session,
        out string? error)
    {
        session = null;
        error = null;
        try
        {
            var player = BattlePreparation.CloneCity(playerRun.City);
            CityState opponent = mirrorMatch
                ? BattlePreparation.CloneCity(playerRun.City)
                : RunBootstrap.CreateProceduralRun(
                    playerRun.Config,
                    playerRun.Prepared,
                    OpponentRunSeed(playerRun)).City;
            var battleSeed = Mulberry32Rng.BattleSeed(playerRun.Seed, Math.Max(1, playerRun.Round));
            var result = BattlePreparation.PrepareBattle(
                player,
                opponent,
                playerRun.Config,
                playerRun.Prepared,
                battleSeed);
            if (result is BattlePreparationResult.Fail fail)
            {
                error = DescribeFailure(fail);
                return false;
            }

            var battle = ((BattlePreparationResult.Ok)result).Context;
            var table = TerrainTableRuntime.FromConfig(playerRun.Prepared.Procedural);
            var navBuildings = BattlePreparation.NavigationBuildings(battle);
            var manager = new NavigationMaskManager(battle.Battlefield, table);
            manager.Initialize(navBuildings);
            session = new BattlefieldPreviewSession(battle, manager, navBuildings);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static string OpponentRunSeed(RunState run) =>
        Mulberry32Rng.DeriveSeed(run.Seed, $"preview-opponent:{Math.Max(1, run.Round)}");

    public static BattlefieldPreviewSession FromPreparedBattle(PreparedBattle battle)
    {
        var table = TerrainTableRuntime.FromConfig(battle.Prepared.Procedural);
        var navBuildings = BattlePreparation.NavigationBuildings(battle);
        var manager = new NavigationMaskManager(battle.Battlefield, table);
        manager.Initialize(navBuildings);
        return new BattlefieldPreviewSession(battle, manager, navBuildings);
    }

    public static string DescribeFailure(BattlePreparationResult.Fail fail)
    {
        var sb = new StringBuilder();
        sb.Append(fail.Message);
        if (fail.Issues is { Count: > 0 } issues)
        {
            sb.AppendLine();
            foreach (var issue in issues.Take(8))
                sb.AppendLine($"  • {issue.Side} {issue.BuildingId}: {issue.Issue}");
            if (issues.Count > 8)
                sb.AppendLine($"  • …and {issues.Count - 8} more");
        }

        if (fail.Connectivity is { } connectivity && !connectivity.Viable)
        {
            sb.AppendLine();
            sb.Append("Route connectivity failed.");
        }

        return sb.ToString().Trim();
    }

    public bool IsBuildingAlive(int side, int buildingIndexOnSide)
    {
        var navIndex = NavigationIndex(side, buildingIndexOnSide);
        return MaskManager.Buildings[navIndex].Alive;
    }

    public int AliveBuildingCount()
    {
        var count = 0;
        for (var side = 0; side < 2; side++)
        {
            var list = OriginalBattle.Buildings[side];
            for (var i = 0; i < list.Count; i++)
            {
                if (IsBuildingAlive(side, i))
                    count++;
            }
        }

        return count;
    }

    public bool TryRemoveBuildingAt(int worldX, int worldY, out string? reason)
    {
        reason = null;
        var cellIndex = Battlefield.IndexOf(worldX, worldY);
        if (cellIndex is null)
        {
            reason = "No tile at that coordinate.";
            return false;
        }

        if (!TryFindPreparedBuilding(cellIndex.Value, out var side, out var buildingIndex, out var building))
        {
            reason = "No building on that tile.";
            return false;
        }

        var kind = BuildingKind(side, building.Id);
        if (BuildingCatalog.IsHeadquartersKind(kind))
        {
            reason = "Headquarters cannot be removed in preview.";
            return false;
        }

        var navIndex = NavigationIndex(side, buildingIndex);
        if (!MaskManager.Buildings[navIndex].Alive)
        {
            reason = "Building already removed.";
            return false;
        }

        var nextRevision = MaskManager.Revision + 1;
        MaskManager.RegenerateAfterRemovals(_navigationBuildings, [navIndex], nextRevision);
        _influence[side] = null;
        _food[side] = null;
        return true;
    }

    public void ResetPreviewDestruction()
    {
        MaskManager.Initialize(_navigationBuildings);
        Array.Clear(_influence);
        Array.Clear(_food);
    }

    public string BuildingKind(int side, string buildingId)
    {
        var city = OriginalBattle.Cities[side];
        return city.Buildings.First(b => b.Id == buildingId).Kind;
    }

    public PreparedBuilding? BuildingAtWorld(int worldX, int worldY)
    {
        var index = Battlefield.IndexOf(worldX, worldY);
        if (index is null) return null;
        return TryFindPreparedBuilding(index.Value, out _, out _, out var building) ? building : null;
    }

    public (int Side, int BuildingIndex, PreparedBuilding Building)? BuildingOccupancyAt(int worldX, int worldY)
    {
        var index = Battlefield.IndexOf(worldX, worldY);
        if (index is null) return null;
        return TryFindPreparedBuilding(index.Value, out var side, out var buildingIndex, out var building)
            ? (side, buildingIndex, building)
            : null;
    }

    public BattlefieldPreviewTileInfo ProbeTile(int worldX, int worldY, BattleSide maskSide)
    {
        var info = new BattlefieldPreviewTileInfo { WorldX = worldX, WorldY = worldY };
        var index = Battlefield.IndexOf(worldX, worldY);
        if (index is null) return info;

        info.CellIndex = index.Value;
        var cell = Battlefield.CellAt(new GridCoord(worldX, worldY));
        if (cell is null) return info;

        info.Terrain = cell.Terrain;
        info.TerritoryRegion = cell.Region;
        info.OwnerSide = cell.OwnerSide;

        for (var side = 0; side < 2; side++)
        {
            var region = Battlefield.Cities[side];
            var local = BattlefieldGeometry.WorldToLocalCell(region, new GridCoord(worldX, worldY));
            if (local.X >= region.LocalBounds.X && local.X < region.LocalBounds.X + region.LocalBounds.W
                && local.Y >= region.LocalBounds.Y && local.Y < region.LocalBounds.Y + region.LocalBounds.H)
            {
                info.LocalCity = local;
                info.LocalCitySide = (BattleSide)side;
                break;
            }
        }

        if (BuildingOccupancyAt(worldX, worldY) is { } occ && IsBuildingAlive(occ.Side, occ.BuildingIndex))
        {
            info.BuildingId = occ.Building.Id;
            info.BuildingKind = BuildingKind(occ.Side, occ.Building.Id);
            info.BuildingSide = (BattleSide)occ.Side;
            if (occ.Building.Output is { } output)
            {
                info.HasMilitaryOutput = true;
                info.MilitaryOutputFacing = output.Facing;
            }
        }

        var masks = Masks;
        info.PhysicalBlocked = masks.PhysicalBlocked[index.Value] != 0;
        info.GeneralNavigable = masks.GeneralNavigable[index.Value] != 0;
        info.PlayerAdvancePermitted = masks.Sides[0].AdvancePermitted[index.Value] != 0;
        info.EnemyAdvancePermitted = masks.Sides[1].AdvancePermitted[index.Value] != 0;
        var sideLayer = masks.Sides[(int)maskSide];
        info.DirectionalExclusion = sideLayer.DirectionalExclusion[index.Value] != 0;
        info.OpeningDistanceUp = sideLayer.OpeningDistanceUp[index.Value];
        info.OpeningDistanceDown = sideLayer.OpeningDistanceDown[index.Value];
        return info;
    }

    private bool TryFindPreparedBuilding(
        int cellIndex,
        out int side,
        out int buildingIndex,
        out PreparedBuilding building)
    {
        for (side = 0; side < 2; side++)
        {
            var list = OriginalBattle.Buildings[side];
            for (buildingIndex = 0; buildingIndex < list.Count; buildingIndex++)
            {
                building = list[buildingIndex];
                foreach (var cell in building.Cells)
                {
                    var idx = Battlefield.IndexOf(cell);
                    if (idx == cellIndex)
                        return true;
                }
            }
        }

        building = null!;
        side = buildingIndex = -1;
        return false;
    }

    private int NavigationIndex(int side, int buildingIndexOnSide)
    {
        var offset = 0;
        for (var s = 0; s < side; s++)
            offset += OriginalBattle.Buildings[s].Count;
        return offset + buildingIndexOnSide;
    }
}

public sealed class BattlefieldPreviewTileInfo
{
    public int WorldX { get; set; }
    public int WorldY { get; set; }
    public int? CellIndex { get; set; }
    public string? Terrain { get; set; }
    public string? TerritoryRegion { get; set; }
    public BattleSide? OwnerSide { get; set; }
    public GridCoord? LocalCity { get; set; }
    public BattleSide? LocalCitySide { get; set; }
    public string? BuildingId { get; set; }
    public string? BuildingKind { get; set; }
    public BattleSide? BuildingSide { get; set; }
    public bool HasMilitaryOutput { get; set; }
    public int MilitaryOutputFacing { get; set; }
    public bool PhysicalBlocked { get; set; }
    public bool GeneralNavigable { get; set; }
    public bool PlayerAdvancePermitted { get; set; }
    public bool EnemyAdvancePermitted { get; set; }
    public bool DirectionalExclusion { get; set; }
    public short OpeningDistanceUp { get; set; }
    public short OpeningDistanceDown { get; set; }

    public string Format(BattleSide maskSide)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"World ({WorldX}, {WorldY})");
        if (LocalCity is { } local && LocalCitySide is { } localSide)
            sb.AppendLine($"Local {localSide} ({local.X}, {local.Y})");
        if (Terrain is not null)
            sb.AppendLine($"Terrain: {Terrain}");
        if (TerritoryRegion is not null)
            sb.AppendLine($"Territory: {TerritoryRegion}" + (OwnerSide is { } owner ? $" ({owner})" : ""));
        if (BuildingKind is not null)
            sb.AppendLine($"Building: {BuildingKind} ({BuildingSide}) id={BuildingId}");
        if (HasMilitaryOutput)
            sb.AppendLine($"Military output facing: {MilitaryOutputFacing}");
        sb.AppendLine($"Physical blocked: {PhysicalBlocked}");
        sb.AppendLine($"General navigable: {GeneralNavigable}");
        sb.AppendLine($"Player advance: {PlayerAdvancePermitted}");
        sb.AppendLine($"Enemy advance: {EnemyAdvancePermitted}");
        sb.AppendLine($"{maskSide} directional exclusion: {DirectionalExclusion}");
        sb.AppendLine(
            $"{maskSide} opening up/down: {OpeningDistanceUp}/{OpeningDistanceDown}");
        return sb.ToString().TrimEnd();
    }
}