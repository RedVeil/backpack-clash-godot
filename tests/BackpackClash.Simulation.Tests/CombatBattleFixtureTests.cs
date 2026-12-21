using System.Text.Json;
using System.Text.Json.Nodes;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public class CombatBattleFixtureTests
{
    internal const string Mixed = "battles/mixed-vs-military-seed-43.json";
    internal const string Ranged = "battles/ranged-vs-defensive-seed-53.json";
    internal const string Destruction = "destruction/mask-regeneration-seed-33.json";
    internal const string Economy = "economy/production-seed-13.json";
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static void Match(JsonElement expected, object actual) =>
        Assert.Equal(CanonicalJson.Encode(expected), CanonicalJson.Encode(JsonSerializer.SerializeToElement(actual, Json)));

    [Fact]
    public void RigidOutputsRejectSeed53BeforeTickZero()
    {
        var input = G07TestSupport.LoadFixture(Ranged).Input;
        var (config, prepared) = G07TestSupport.LoadDev();
        var result = BattlePreparation.PrepareBattle(G07TestSupport.LoadCity(input.GetProperty("player"), config),
            G07TestSupport.LoadCity(input.GetProperty("enemy"), config), config, prepared,
            input.GetProperty("battleSeed").GetString()!);
        var failure = Assert.IsType<BattlePreparationResult.Fail>(result);
        Assert.Equal("invalid-deployment", failure.Code);
        Assert.Equal(new[] { ("archery-2", "occupied", new GridCoord(3, 11)),
            ("archery-3", "unowned", new GridCoord(12, 8)) },
            failure.Issues!.Select(i => (i.BuildingId, i.Issue, i.WorldCell!.Value)));
    }

    // Isolate G09 at the prepared input boundary. Both frozen archery buildings
    // have rotation zero and the same north output. Supply that single authored
    // anchor to G07 in this test only. Production never interprets saved facing.
    internal static PreparedBattle FrozenRangedProjection(GodotFixture fixture)
    {
        var body = JsonNode.Parse(G07TestSupport.LoadDev().Config.Body.GetRawText())!;
        foreach (var kind in new[] { "archery", "crossbowmen", "longbowmen", "skirmishers" })
            body["buildings"]![kind]!["output"] = JsonSerializer.SerializeToNode(new { x = 1, y = -1, facing = 3 });
        var config = ConfigDocument.LoadConfig(JsonSerializer.SerializeToElement(body)).Config;
        var prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings);
        var input = fixture.Input;
        var result = BattlePreparation.PrepareBattle(G07TestSupport.LoadCity(input.GetProperty("player"), config),
            G07TestSupport.LoadCity(input.GetProperty("enemy"), config), config, prepared,
            input.GetProperty("battleSeed").GetString()!);
        var battle = Assert.IsType<BattlePreparationResult.Ok>(result).Context;
        Assert.Equal(new GridCoord(1, 8), battle.Buildings[0][1].Output!.Value.Cell);
        Assert.Equal(new GridCoord(10, 5), battle.Buildings[0][2].Output!.Value.Cell);
        return battle;
    }

    [Theory]
    [InlineData(Mixed)]
    [InlineData(Ranged)]
    public void FrozenPreparedCombatMatchesEveryFrame(string path)
    {
        var fixture = G07TestSupport.LoadFixture(path);
        var battle = path == Ranged ? FrozenRangedProjection(fixture) : G07TestSupport.PrepareFixture(fixture);
        var session = new BattleSession(battle, new(true, true, fixture.Input.GetProperty("duration").GetDouble()));
        var r = session.RunToCompletion();
        var frames = session.Frames.Select(SerializeFrame).ToArray();
        var samples = new[] { 0, 40, 80, 200, r.Ticks }.Concat(r.Deaths.Select(d => d.Tick))
            .Where(i => i <= r.Ticks).Distinct().Order().Select(i => frames[i]);
        var frameDigest = Sha256Hex.Hash(CanonicalJson.Encode(frames));
        Match(fixture.Expected, new
        {
            r.Outcome, r.EndReason, r.Duration, r.PlayerKeepDestroyedAt, r.EnemyKeepDestroyedAt,
            r.PlayerSpawned, r.EnemySpawned, r.PlayerDestroyedIds, r.EnemyDestroyedIds,
            r.PlayerEndGold, r.Loot, r.Deaths, r.Diagnostics!.Sand, frameDigest, samples
        });
    }

    [Fact]
    public void ProductionAndBothBalances()
    {
        var fixture = G07TestSupport.LoadFixture(Economy);
        var session = new BattleSession(G07TestSupport.PrepareFixture(fixture),
            new(true, true, fixture.Input.GetProperty("duration").GetDouble()));
        var r = session.RunToCompletion();
        Match(fixture.Expected, new
        {
            r.Outcome, r.EndReason, r.PlayerSpawned, r.EnemySpawned, r.PlayerEndGold, r.Loot,
            endGold = new[] { r.PlayerEndGold, r.EnemyEndGold },
            samples = new[] { 0, 20, 40, r.Ticks }.Select(i => SerializeFrame(session.Frames[i]))
        });
    }

    [Fact]
    public void LiveDestructionAndRegeneration()
    {
        var fixture = G07TestSupport.LoadFixture(Destruction);
        var r = new BattleSession(G07TestSupport.PrepareFixture(fixture), new(false, true, 20)).RunToCompletion();
        Match(fixture.Expected.GetProperty("battle"), new { r.Outcome, r.Deaths, r.Diagnostics!.Sand.MaskRegenerations });
    }

    private static object SerializeFrame(BattleFrame frame)
    {
        object Side(BattleSide side) => new
        {
            hp = frame.Buildings.Where(b => b.Side == side).Select(b => b.Hp),
            cycle = frame.Buildings.Where(b => b.Side == side).Select(b => b.Cycle),
            units = frame.Units.Where(u => u.Side == side).Select(u => new
            {
                x = u.Cell.X + 0.5, y = u.Cell.Y + 0.5, hp = u.Hp, kind = u.Kind,
                intent = u.Intent, target = u.Target, targetX = u.TargetX, targetY = u.TargetY
            })
        };
        return new { index = frame.Tick, t = frame.Time, player = Side(BattleSide.Player), enemy = Side(BattleSide.Enemy) };
    }
}
