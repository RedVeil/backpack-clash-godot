using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public static class BattlePreparation
{
    public const string BattlefieldStreamVersion = "battlefield:v1";
    public const string FullMapBattlefieldVersionV2 = "battlefield:full-map-v2";

    /// <summary>Inspect a full-map matchup without starting combat or modifying either city.</summary>
    public static BattlePreparationResult PrepareBattle(
        CityState player,
        CityState opponent,
        GameConfigRoot config,
        PreparedProceduralTerritory prepared,
        string seed)
    {
        Mulberry32Rng rng;
        try
        {
            rng = new Mulberry32Rng(seed);
        }
        catch (ArgumentException)
        {
            return new BattlePreparationResult.Fail(
                "invalid-seed",
                "A battle needs a mulberry32-1 seed with a uint32 state.");
        }

        if (config.Territory is not TerritoryConfig.Procedural)
        {
            return new BattlePreparationResult.Fail(
                "assembly-failed",
                "The city map does not match the configured complete-map rules.",
                AssemblyCause: new BattlefieldAssemblyResult.Fail(
                    "incompatible-maps",
                    "The city map does not match the configured complete-map rules."));
        }

        var cities = new[] { CloneCity(player), CloneCity(opponent) };
        var fullMap = prepared.Procedural.FullMap;
        var battlefieldConfig = prepared.Procedural.Battlefield;
        for (var side = 0; side < 2; side++)
        {
            if (!TerritoryValidation.IsCompleteMapCityValid(cities[side].Territory, prepared.Limits, fullMap))
                return IncompatibleMaps();
        }

        var assembled = BattlefieldAssembly.AssembleFullMapBattlefield(
            cities[0].Territory.Map!,
            cities[1].Territory.Map!,
            battlefieldConfig.MaxWidth,
            battlefieldConfig.MaxHeight);
        if (assembled is BattlefieldAssemblyResult.Fail assemblyFail)
            return new BattlePreparationResult.Fail("assembly-failed", assemblyFail.Message, AssemblyCause: assemblyFail);

        var battlefield = ((BattlefieldAssemblyResult.Ok)assembled).Battlefield;
        var left = ProjectCity(cities[0], BattleSide.Player, battlefield, config, prepared);
        if (left is BattlePreparationResult.Fail leftFail) return leftFail;
        var right = ProjectCity(cities[1], BattleSide.Enemy, battlefield, config, prepared);
        if (right is BattlePreparationResult.Fail rightFail) return rightFail;

        var leftOk = (CityProjectionResult.Ok)left;
        var rightOk = (CityProjectionResult.Ok)right;
        var issues = leftOk.Issues.Concat(rightOk.Issues).ToList();
        if (issues.Count > 0)
        {
            return new BattlePreparationResult.Fail(
                "invalid-deployment",
                "One or more military outputs cannot spawn a unit.",
                Issues: issues);
        }

        var table = TerrainTableRuntime.FromConfig(prepared.Procedural);
        var projections = new[]
        {
            new BattlePreparationRoutes.CityProjection(leftOk.Buildings, leftOk.Headquarters, leftOk.Occupied),
            new BattlePreparationRoutes.CityProjection(rightOk.Buildings, rightOk.Headquarters, rightOk.Occupied),
        };
        var plan = BattlePreparationRoutes.PlanPermanentEndpoints(battlefield, table, projections);
        if (plan is BattlePreparationRoutes.PermanentEndpointPlan.Fail planFail)
        {
            return new BattlePreparationResult.Fail(
                "permanent-terrain-obstruction",
                "Permanent terrain cuts off every approach to a headquarters.",
                HeadquartersWithoutApproach: planFail.Sides);
        }

        var planOk = (BattlePreparationRoutes.PermanentEndpointPlan.Ok)plan;
        var requiredRoutes = battlefieldConfig.Neutral.MinRoutes;
        var routeInputs = new NeutralRouteInputs(
            EndpointsLeft: planOk.Endpoints[0],
            EndpointsRight: planOk.Endpoints[1],
            HeadquartersOutputsLeft: planOk.HeadquartersRoutes.HeadquartersOutputsLeft,
            HeadquartersOutputsRight: planOk.HeadquartersRoutes.HeadquartersOutputsRight,
            HeadquartersApproachesLeft: planOk.HeadquartersRoutes.HeadquartersApproachesLeft,
            HeadquartersApproachesRight: planOk.HeadquartersRoutes.HeadquartersApproachesRight);
        var checkedRoutes = NeutralRoutes.CheckNeutralRoutes(battlefield, table, requiredRoutes, routeInputs);
        if (checkedRoutes is NeutralRouteCheckResult.Fail routeFail)
        {
            return new BattlePreparationResult.Fail(
                "route-inspection-failed",
                routeFail.Message,
                RouteCause: routeFail);
        }

        var connectivity = ((NeutralRouteCheckResult.Ok)checkedRoutes).Connectivity;
        if (!connectivity.Viable)
        {
            return new BattlePreparationResult.Fail(
                "permanent-terrain-obstruction",
                "Permanent terrain prevents the required routes between cities or from military outputs.",
                Connectivity: connectivity);
        }

        try
        {
            BattlefieldMovementValidation.Validate(
                battlefield, table, config.Fight.SmashBreakCost, config.Fight.AvoidBreakCost);
        }
        catch (MovementCostOverflowException error)
        {
            return new BattlePreparationResult.Fail(MovementCostOverflowException.ErrorCode, error.Message);
        }

        var deployment = BattlePreparationRoutes.CheckDeploymentRoutes(
            battlefield, table, requiredRoutes, projections);
        if (deployment is NeutralRouteCheckResult.Fail deploymentFail)
        {
            return new BattlePreparationResult.Fail(
                "route-inspection-failed",
                deploymentFail.Message,
                RouteCause: deploymentFail);
        }

        _ = rng.Derive(BattlefieldStreamVersion);
        FoodNetwork.PrepareClone(config, player, cities[0]);
        FoodNetwork.PrepareClone(config, opponent, cities[1]);
        return new BattlePreparationResult.Ok(new PreparedBattle(
            cities,
            config,
            prepared,
            rng.Seed,
            battlefield,
            battlefield.Width,
            battlefield.Height,
            [leftOk.Buildings, rightOk.Buildings],
            new PreparedNeutralTerrain(
                cities[0].Territory.Map!.Version,
                rng.Seed,
                battlefieldConfig.Neutral,
                0,
                0,
                NeutralRoutes.MeasureNeutralTerrain(battlefield),
                connectivity,
                planOk.Approaches),
            (TacticalDeployment)deployment));
    }

    public static IReadOnlyList<NavigationBuilding> NavigationBuildings(PreparedBattle battle)
    {
        var buildings = new List<NavigationBuilding>();
        for (var side = 0; side < 2; side++)
        {
            foreach (var building in battle.Buildings[side])
            {
                var cells = building.Cells.Select(cell =>
                {
                    var index = battle.Battlefield.IndexOf(cell);
                    if (index is null)
                        throw new InvalidOperationException($"Building {building.Id} is off the battlefield.");
                    return index.Value;
                }).ToList();
                buildings.Add(new NavigationBuilding((BattleSide)side, cells));
            }
        }
        return buildings;
    }

    private static BattlePreparationResult.Fail IncompatibleMaps()
    {
        const string message = "The city map does not match the configured complete-map rules.";
        return new BattlePreparationResult.Fail(
            "assembly-failed",
            message,
            AssemblyCause: new BattlefieldAssemblyResult.Fail("incompatible-maps", message));
    }

    public static CityState CloneCity(CityState city) => city with
    {
        Buildings = city.Buildings.Select(building => building with { Cells = building.Cells.ToArray() }).ToArray(),
    };

    private abstract record CityProjectionResult
    {
        public sealed record Ok(
            IReadOnlyList<PreparedBuilding> Buildings,
            PreparedBuilding Headquarters,
            HashSet<int> Occupied,
            IReadOnlyList<DeploymentIssue> Issues) : CityProjectionResult;
    }

    private static object ProjectCity(
        CityState city,
        BattleSide side,
        AssembledBattlefield battlefield,
        GameConfigRoot config,
        PreparedProceduralTerritory prepared)
    {
        var region = battlefield.Cities[(int)side];
        var occupied = new HashSet<int>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var buildings = new List<PreparedBuilding>();
        var issues = new List<DeploymentIssue>();
        PreparedBuilding? headquarters = null;
        var table = TerrainTableRuntime.FromConfig(prepared.Procedural);

        foreach (var building in city.Buildings)
        {
            if (!config.Buildings.ContainsKey(building.Kind) || !ids.Add(building.Id)
                || building.Rot is < 0 or > 3 || building.Facing is < 0 or > 3)
            {
                return new BattlePreparationResult.Fail(
                    "invalid-footprint",
                    "A building has an unknown kind, duplicate id, or invalid placement.",
                    side,
                    building.Id);
            }

            var expected = PlacementRuntime.CellsFor(config, building.Kind, building.X, building.Y, building.Rot)
                .Select(cell => Territory.TerritoryGeometry.CoordKey(cell.X, cell.Y))
                .ToHashSet(StringComparer.Ordinal);
            if (building.Cells.Count != expected.Count)
            {
                return new BattlePreparationResult.Fail(
                    "invalid-footprint",
                    "Occupied cells do not match the placed footprint.",
                    side,
                    building.Id);
            }

            foreach (var cell in building.Cells)
            {
                if (!expected.Remove(Territory.TerritoryGeometry.CoordKey(cell.X, cell.Y)))
                {
                    return new BattlePreparationResult.Fail(
                        "invalid-footprint",
                        "Occupied cells do not match the placed footprint.",
                        side,
                        building.Id);
                }
            }

            var world = BattlefieldGeometry.LocalToWorldBuilding(region, building.Cells);
            if (world.Bounds.W != building.W || world.Bounds.H != building.H)
            {
                return new BattlePreparationResult.Fail(
                    "invalid-footprint",
                    "Building bounds do not match the occupied cells.",
                    side,
                    building.Id);
            }

            foreach (var cell in world.Cells)
            {
                var index = battlefield.IndexOf(cell);
                if (index is null || battlefield.CellAt(cell)?.OwnerSide != side || !occupied.Add(index.Value))
                {
                    return new BattlePreparationResult.Fail(
                        "invalid-footprint",
                        "A projected building cell is outside its owned land or overlaps another building.",
                        side,
                        building.Id,
                        cell);
                }
            }

            var occupancy = TerritoryParcelGeometry.BuildOccupancyIndex(city.Territory);
            var construction = TerrainConstruction.CheckConstruction(
                occupancy,
                building.Cells.Select(c => new Coord(c.X, c.Y)).ToList(),
                table,
                TerrainConstruction.RequirementsForBuilding(building.Kind, prepared.Procedural, null));
            if (construction is ConstructionCheck.Fail fail)
            {
                GridCoord? at = fail.At is { } local
                    ? BattlefieldGeometry.LocalToWorldCell(region, new GridCoord(local.X, local.Y))
                    : null;
                return new BattlePreparationResult.Fail(
                    "invalid-footprint",
                    fail.Message,
                    side,
                    building.Id,
                    at);
            }

            var centroid = world.Cells.Aggregate((X: 0.0, Y: 0.0), (sum, cell) => (sum.X + cell.X + 0.5, sum.Y + cell.Y + 0.5));
            centroid = (centroid.X / world.Cells.Count, centroid.Y / world.Cells.Count);

            MilitaryOutput? localOutput = null;
            if (BuildingCatalog.IsMilitaryKind(config, building.Kind))
            {
                var resolved = BuildingFacing.ResolvedOutput(building, config);
                if (resolved is not null)
                    localOutput = new MilitaryOutput(new GridCoord(resolved.Value.Cell.X, resolved.Value.Cell.Y), resolved.Value.Facing);
            }

            var projected = new PreparedBuilding(
                building.Id,
                world.Bounds,
                world.Cells,
                centroid,
                BattlefieldGeometry.LocalToWorldOutput(region, localOutput));
            if (BuildingCatalog.IsHeadquartersKind(building.Kind))
            {
                if (headquarters is not null)
                {
                    return new BattlePreparationResult.Fail(
                        "invalid-headquarters",
                        "A city must have exactly one headquarters.",
                        side);
                }
                headquarters = projected;
            }
            buildings.Add(projected);
        }

        if (headquarters is null)
        {
            return new BattlePreparationResult.Fail(
                "invalid-headquarters",
                "A city must have exactly one headquarters.",
                side);
        }

        for (var i = 0; i < buildings.Count; i++)
        {
            var source = city.Buildings[i];
            if (!BuildingCatalog.IsMilitaryKind(config, source.Kind)) continue;
            var worldCell = buildings[i].Output?.Cell;
            var localCell = worldCell is { } world ? BattlefieldGeometry.WorldToLocalCell(region, world) : (GridCoord?)null;
            var index = worldCell is { } wc ? battlefield.IndexOf(wc) : null;
            string? issue = localCell is null || index is null
                ? "bounds"
                : LandCheck.OutputLandIssue(city.Territory, new FootprintCell(localCell.Value.X, localCell.Value.Y), prepared);
            if (issue is null && index is null) issue = "bounds";
            if (issue is null && index is not null)
            {
                var terrain = battlefield.TerrainAtIndex(index.Value)!;
                if (!TerrainMovement.IsTraversable(table, terrain)) issue = "impassable";
                else if (occupied.Contains(index.Value)) issue = "occupied";
            }
            if (issue is not null)
                issues.Add(new DeploymentIssue(side, source.Id, issue, localCell, worldCell));
        }

        return new CityProjectionResult.Ok(buildings, headquarters, occupied, issues);
    }
}
