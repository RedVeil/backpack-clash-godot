using System.Text.Json;
using System.Text.Json.Serialization;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Terrain;
using Xunit;
using static BackpackClash.Simulation.Tests.CombatBattleFixtureTests;

namespace BackpackClash.Simulation.Tests;

public class CombatScenarioFixtureTests
{
    private static readonly GameConfigRoot Config = G07TestSupport.LoadDev().Config;

    public static IEnumerable<object[]> Scenarios()
    {
        foreach (var category in new[] { "lanes", "targeting" })
        foreach (var file in Directory.EnumerateFiles(Path.Combine(G07TestSupport.RepoRoot, "fixtures/godot", category), "*.json"))
            yield return [category + "/" + Path.GetFileName(file)];
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void ReplayPortableScenario(string path)
    {
        var fixture = G07TestSupport.LoadFixture(path);
        var input = fixture.Input;
        object actual = fixture.Id switch
        {
            "hq-bands-from-keep-footprints" => new { bands = CombatWorld.OpposingBands(Buildings(input)) },
            "deployment-lanes-preserve-rows" => new
            {
                scenarios = input.GetProperty("scenarios").EnumerateArray().Select(i => Replay(i, "deployment"))
            },
            "hq-attraction-blocked-own-neutral" => new
            {
                ownCity = Replay(input.GetProperty("ownCity"), "own"),
                neutralStep = Replay(input.GetProperty("neutralStep"), "neutral")
            },
            "los-and-building-fallback" => new { los = Sight(input.GetProperty("ray")), strike = Replay(input, "strike") },
            _ => Replay(input, fixture.Id)
        };
        Match(fixture.Expected, actual);
    }

    private static Structure[] Buildings(JsonElement input) => input.GetProperty("buildings").EnumerateArray()
        .Where(b => b.GetProperty("alive").GetBoolean())
        .Select(b => new Structure(b.GetProperty("id").GetString()!, b.GetProperty("side").Deserialize<BattleSide>(),
            Config.Buildings[b.GetProperty("kind").GetString()!], b.GetProperty("cells").Deserialize<GridCoord[]>(Json)!))
        .ToArray();

    private static object Sight(JsonElement ray)
    {
        var from = ray.GetProperty("origin").Deserialize<GridCoord>(Json);
        var to = ray.GetProperty("target").Deserialize<GridCoord>(Json);
        object Check(string terrain)
        {
            var field = G07TestSupport.AssemblePaintedWorld(8, 7, 1, (x, y) => x == 4 && y == 3 ? terrain : "grass");
            var world = new CombatWorld(field, TerrainTableRuntime.Provisional, Config.Fight, [], false);
            var hit = world.Blocker(from, to);
            return hit is { } h
                ? new { eligible = false, h.Index, reason = "terrain", role = h.Role.ToString().ToLowerInvariant(), h.Terrain }
                : new { eligible = true };
        }
        return new { grass = Check("grass"), water = Check("water"), rock = Check("rock"), forest = Check("forest") };
    }

    private static CombatWorld Reconstruct(JsonElement input)
    {
        var layout = input.GetProperty("paintedLayout");
        int width = layout.GetProperty("playerWidth").GetInt32();
        int neutral = layout.GetProperty("neutralWidth").GetInt32();
        int height = layout.GetProperty("mapHeight").GetInt32();
        Assert.Equal(width, layout.GetProperty("enemyWidth").GetInt32());
        var cells = input.GetProperty("battlefield").GetProperty("cells");
        var field = G07TestSupport.AssemblePaintedWorld(width, height, neutral / 2,
            (x, y) => cells[y * (2 * width + neutral) + x].GetProperty("terrain").GetString()!);
        var world = new CombatWorld(field, TerrainTableRuntime.Provisional, Config.Fight, Buildings(input), true);
        input.GetProperty("hqBands").Deserialize<HqBand?[]>(Json)!.CopyTo(world.Bands, 0);
        var simulation = input.GetProperty("simulation");
        Assert.Equal(3, simulation.GetProperty("combatRevision").GetInt32());
        Assert.Equal(simulation.GetProperty("tickDt").GetDouble(), world.Dt);
        Assert.Empty(input.GetProperty("memory").EnumerateArray());
        Match(simulation.GetProperty("forwardRouteMissing"), world.Masks.Diagnostics.BySide.Select(s => !s.ForwardRouteExists));
        Match(input.GetProperty("navigation"), new
        {
            world.Masks.Revision, world.Masks.Width, world.Masks.Height, world.Masks.Diagnostics,
            physicalBlocked = world.Masks.PhysicalBlocked.Select(b => (int)b),
            enclosed = world.Masks.Enclosed.Select(b => (int)b),
            generalStrategicExclusion = world.Masks.GeneralStrategicExclusion.Select(b => (int)b),
            generalNavigable = world.Masks.GeneralNavigable.Select(b => (int)b),
            sides = world.Masks.Sides.Select(s => new
            {
                navigable = s.Navigable.Select(b => (int)b),
                friendlyBuildingBlocked = s.FriendlyBuildingBlocked.Select(b => (int)b),
                directionalExclusion = s.DirectionalExclusion.Select(b => (int)b),
                advancePermitted = s.AdvancePermitted.Select(b => (int)b),
                s.OpeningDistanceUp, s.OpeningDistanceDown
            })
        });
        foreach (var row in input.GetProperty("units").EnumerateArray())
        {
            double Number(string key) => row.GetProperty(key).GetDouble();
            var spec = Config.Units[row.GetProperty("kind").GetString()!] with
            {
                Speed = Number("speed"), Damage = Number("damage"), Interval = Number("interval"),
                AttackKind = Enum.Parse<UnitAttackKind>(row.GetProperty("attackKind").GetString()!, true),
                AttackRange = row.GetProperty("attackRange").GetInt32(), AcquisitionRange = Number("acquisitionRange"),
                Order = Enum.Parse<UnitOrderKind>(row.GetProperty("order").GetString()!, true),
                AttackBuildings = row.GetProperty("attackBuildings").GetBoolean(),
                PeelToUnits = row.GetProperty("peelToUnits").GetBoolean()
            };
            world.Add(new Fighter(row.GetProperty("id").GetInt32(), row.GetProperty("side").Deserialize<BattleSide>(),
                spec, [row.GetProperty("cell").Deserialize<GridCoord>(Json)])
            {
                MoveAcc = Number("moveAcc"), Cooldown = Number("cooldown"), Hp = Number("hp")
            });
        }
        return world;
    }

    private static object Replay(JsonElement input, string scenario)
    {
        var world = Reconstruct(input);
        var simulation = input.GetProperty("simulation");
        int tick = simulation.GetProperty("tick").GetInt32();
        int duration = simulation.GetProperty("durationTicks").Deserialize<int?>() ?? 1;
        GridCoord[] Positions() => world.Units.Select(u => u.Cell).ToArray();
        var trace = new List<GridCoord[]> { Positions() };
        var budgets = world.Units.Select(u => u.MoveAcc).ToArray();
        for (int n = 0; n < duration; n++)
        {
            world.Step(tick + n);
            if (n == 0) Match(input.GetProperty("movementPlanning"),
                world.Units.Select((unit, i) => Planning(unit, budgets[i], world.Dt)));
            trace.Add(Positions());
        }
        Assert.Equal(0, world.Stats!.AtomicExecutionFailures);
        var first = world.Units[0];
        var final = first.Cell;
        var finalMemory = world.Units.OrderBy(u => u.Id).Select(MemoryOf);
        GridCoord? Moved(int i) => world.Units[i].Moved ? world.Units[i].Cell : null;
        switch (scenario)
        {
            case "deployment": return new { row = trace[0][0].Y, finalX = final.X, finalY = final.Y, trace, finalMemory };
            case "own": return new { final, trace, maxX = trace.Max(c => c[0].X), finalMemory };
            case "neutral": return new { final = Moved(0), debug = Debug(world, first), finalMemory };
            case "lane-objective-wall-holds-row":
            case "multi-cell-footprint-holds-lane": return new { final, trace, finalMemory };
            case "lane-objective-wall-cleared": return new { final, trace, yIncreased = final.Y > 1, finalMemory };
            case "rear-objective-no-suppression": return new { debug = Debug(world, first), finalMemory };
            case "enemy-ahead-suppresses-hq":
            case "enemy-behind-no-suppression": return new { moverDebug = Debug(world, first), finalMemory };
            case "aggro-overrides-hq-attraction": return new { first.Plan.Behavior, final = Moved(0), finalMemory };
            case "both-armies-open-bypass": return new { player = Moved(0), enemy = Moved(1), finalMemory };
            case "strike":
                world.ApplyStrikes();
                var s = world.Stats.Snapshot();
                return new
                {
                    positions = world.Units.Where(u => u.Moved).Select(u => new object[] { u.Id, u.Cell }),
                    behaviors = world.Units.Select(u => new object[] { u.Id, u.Plan.Behavior }),
                    strikes = world.Attacks.Select(a => new
                    {
                        a.AttackerId, a.BuildingId, a.Damage, kind = a.Kind.ToString().ToLowerInvariant(),
                        fromX = a.From.X + 0.5, fromY = a.From.Y + 0.5, toX = a.To.X + 0.5, toY = a.To.Y + 0.5
                    }),
                    counters = new
                    {
                        s.AlternativeMovements, s.AtomicExecutionFailures, s.ContestedDestinations, s.DependencyLinks,
                        s.OccupancySafeguardActivations, s.RejectedIntentions, s.ResolverPasses, s.StationaryBlockers,
                        s.SuccessfulSteps, s.TargetDeprioritizations, s.TrappedExcluded
                    },
                    finalMemory
                };
            default: throw new InvalidOperationException(scenario);
        }
    }

    private static object Planning(Fighter u, double moveAcc, double dt)
    {
        var p = u.Plan;
        object StepCell(GridCoord c)
        {
            if (c == p.Origin || p.Aim is not { } aim) return c;
            int Distance(GridCoord point) => (point.X - aim.Cell.X) * (point.X - aim.Cell.X)
                + (point.Y - aim.Cell.Y) * (point.Y - aim.Cell.Y);
            return new { c.X, c.Y, reducing = Distance(c) < Distance(p.Origin) };
        }
        return new
        {
            unitId = u.Id, moveAcc, movementBudgetGainPerTick = u.Spec.Speed * dt,
            rankedSteps = p.Steps.Select(c => new { cell = StepCell(c), stay = c == p.Origin }),
            p.Behavior, aimKey = p.Aim?.Key, p.Centerward, p.BuildingFallback, p.Bypass, p.BattlefieldRegion,
            p.HqAttractionEligible, p.LaneMin, p.LaneMax, p.LaneObjectiveSuppresses
        };
    }

    private static object MemoryOf(Fighter u)
    {
        var m = u.Memory;
        return new
        {
            unitId = u.Id, prevX = m.Previous.X, prevY = m.Previous.Y, m.HasPrev, m.PursuitKey, m.FailStreak,
            quietUntil = m.Quiet.Select(q => new object[] { q.Key, q.Value.Until }),
            quietCell = m.Quiet.Select(q => new object[] { q.Key, $"{q.Value.Cell.X},{q.Value.Cell.Y}" }),
            quietAccess = m.Quiet.Select(q => new object[] { q.Key, q.Value.Access.ToString().ToLowerInvariant() }),
            m.RepeatedFailures, m.Excluded, u.Plan.Behavior, m.OrdinarySteps
        };
    }

    private static object Debug(CombatWorld world, Fighter u)
    {
        var d = world.Decision(u);
        var aggro = d.Aggro ?? d.Accepted;
        return JsonSerializer.SerializeToElement(new
        {
            d.Id, d.Side, d.Accepted.X, d.Accepted.Y, d.Behavior, hasAggro = d.AimKey != null,
            aggroX = aggro.X, aggroY = aggro.Y, d.AcquisitionRange, d.AttackRange,
            candidates = d.Candidates.Select((c, rank) => new { c.X, c.Y, rank }), d.Moved,
            acceptedX = d.Accepted.X, acceptedY = d.Accepted.Y, d.RepeatedFailures, d.Excluded,
            d.Centerward, d.BuildingFallback, d.Bypass, d.BandMin, d.BandMax,
            d.BattlefieldRegion, d.HqAttractionEligible, d.LaneMin, d.LaneMax, d.LaneObjectiveSuppresses
        }, new JsonSerializerOptions(Json) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
    }
}
