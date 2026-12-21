using System.Text;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;

namespace BackpackClash.Battlefield;

public sealed record BattlefieldTileInspection(
    int WorldX,
    int WorldY,
    int? LocalX,
    int? LocalY,
    BattleSide? LocalCitySide,
    string Terrain,
    string Territory,
    string? BuildingKind,
    BattleSide? BuildingOwner,
    bool BuildingIsHeadquarters,
    bool BuildingIsMilitary,
    string? MilitaryOutputDescription,
    bool PhysicalBlocked,
    bool GeneralNavigable,
    bool PlayerAdvancePermitted,
    bool EnemyAdvancePermitted,
    bool PlayerDirectionalExclusion,
    bool EnemyDirectionalExclusion,
    BattleSide OpeningSide,
    short OpeningDistanceUp,
    short OpeningDistanceDown)
{
    public string ToDisplayText()
    {
        var builder = new StringBuilder();
        builder.AppendLine($"World: ({WorldX}, {WorldY})");
        builder.AppendLine(LocalCitySide is { } localSide
            ? $"Local city: {SideLabel(localSide)} ({LocalX}, {LocalY})"
            : "Local city: —");
        builder.AppendLine($"Terrain: {Terrain}");
        builder.AppendLine($"Territory: {Territory}");
        if (BuildingKind is null)
            builder.AppendLine("Building: —");
        else
            builder.AppendLine(
                $"Building: {BuildingKind} ({SideLabel(BuildingOwner!.Value)}{(BuildingIsHeadquarters ? ", HQ" : "")}{(BuildingIsMilitary ? ", military" : "")})");
        builder.AppendLine(MilitaryOutputDescription is null
            ? "Military output: —"
            : $"Military output: {MilitaryOutputDescription}");
        builder.AppendLine($"Physical blocked: {YesNo(PhysicalBlocked)}");
        builder.AppendLine($"General navigable: {YesNo(GeneralNavigable)}");
        builder.AppendLine(
            $"Advance permitted: Player {YesNo(PlayerAdvancePermitted)}, Enemy {YesNo(EnemyAdvancePermitted)}");
        builder.AppendLine(
            $"Directional exclusion: Player {YesNo(PlayerDirectionalExclusion)}, Enemy {YesNo(EnemyDirectionalExclusion)}");
        builder.AppendLine(
            $"Openings ({SideLabel(OpeningSide)}): up {OpeningText(OpeningDistanceUp)}, down {OpeningText(OpeningDistanceDown)}");
        return builder.ToString().TrimEnd();
    }

    private static string YesNo(bool value) => value ? "Yes" : "No";

    private static string OpeningText(short distance) =>
        distance < 0 ? "none" : distance.ToString();

    public static string SideLabel(BattleSide side) => side == BattleSide.Player ? "Player" : "Enemy";
}

public static class BattlefieldTileInspector
{
    public static BattlefieldTileInspection? Inspect(
        BattlefieldPreviewSession session,
        int worldX,
        int worldY,
        BattleSide openingSide)
    {
        var battlefield = session.Battle.Battlefield;
        var index = battlefield.IndexOf(worldX, worldY);
        if (index is null) return null;
        var cell = battlefield.CellAt(new GridCoord(worldX, worldY));
        if (cell is null) return null;

        int? localX = null;
        int? localY = null;
        BattleSide? localSide = null;
        if (cell.CitySide is { } citySide)
        {
            localSide = citySide;
            var local = BattlefieldGeometry.WorldToLocalCell(
                battlefield.Cities[(int)citySide],
                new GridCoord(worldX, worldY));
            localX = local.X;
            localY = local.Y;
        }

        string? buildingKind = null;
        BattleSide? buildingOwner = null;
        var buildingIsHq = false;
        var buildingIsMilitary = false;
        if (session.TryGetBuildingAtWorldCell(worldX, worldY, out var building) && building is not null)
        {
            buildingKind = building.Kind;
            buildingOwner = building.Side;
            buildingIsHq = building.IsHeadquarters;
            buildingIsMilitary = building.IsMilitary;
        }

        string? outputDescription = null;
        if (session.TryGetMilitaryOutputAtWorldCell(worldX, worldY, out var outputBuilding, out var output)
            && outputBuilding is not null)
        {
            var facing = CardinalDirectionMath.Label((CardinalDirection)output.Facing);
            outputDescription = $"{outputBuilding.Kind} ({BattlefieldTileInspection.SideLabel(outputBuilding.Side)}) facing {facing}";
        }

        var masks = session.Masks;
        var maskIndex = index.Value;
        var sideIndex = (int)openingSide;
        return new BattlefieldTileInspection(
            worldX,
            worldY,
            localX,
            localY,
            localSide,
            cell.Terrain,
            DescribeTerritory(cell),
            buildingKind,
            buildingOwner,
            buildingIsHq,
            buildingIsMilitary,
            outputDescription,
            masks.PhysicalBlocked[maskIndex] != 0,
            masks.GeneralNavigable[maskIndex] != 0,
            masks.Sides[0].AdvancePermitted[maskIndex] != 0,
            masks.Sides[1].AdvancePermitted[maskIndex] != 0,
            masks.Sides[0].DirectionalExclusion[maskIndex] != 0,
            masks.Sides[1].DirectionalExclusion[maskIndex] != 0,
            openingSide,
            masks.Sides[sideIndex].OpeningDistanceUp[maskIndex],
            masks.Sides[sideIndex].OpeningDistanceDown[maskIndex]);
    }

    public static string Describe(
        BattlefieldPreviewSession session,
        int worldX,
        int worldY,
        BattleSide openingSide) =>
        Inspect(session, worldX, worldY, openingSide)?.ToDisplayText() ?? "Invalid battlefield tile.";

    private static string DescribeTerritory(BattlefieldCell cell) => cell switch
    {
        BattlefieldCell.OwnedCity owned =>
            $"{BattlefieldTileInspection.SideLabel(owned.Owner)} city (owned)",
        BattlefieldCell.LockedCity locked =>
            $"{BattlefieldTileInspection.SideLabel(locked.City)} city (locked)",
        BattlefieldCell.CityGap gap =>
            $"{BattlefieldTileInspection.SideLabel(gap.City)} city gap",
        BattlefieldCell.CentralNeutral => "Combined neutral",
        BattlefieldCell.ExtraNeutral extra =>
            $"{BattlefieldTileInspection.SideLabel(extra.City)} extra neutral",
        _ => cell.Region,
    };
}
