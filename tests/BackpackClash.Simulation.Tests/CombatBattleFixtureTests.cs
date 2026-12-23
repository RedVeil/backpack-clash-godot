using System.Text.Json;
using System.Text.Json.Nodes;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Migration;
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
        var prepared = G07TestSupport.WithCombatRules(
            ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings),
            MigrationReference.CombatRules);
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
    public void PreparedCombatMatchesFrozenContractWithDocumentedIdentityCorrection(string path)
    {
        var fixture = G07TestSupport.LoadFixture(path);
        var battle = path == Ranged ? FrozenRangedProjection(fixture) : G07TestSupport.PrepareFixture(fixture);
        var session = new BattleSession(battle, new(true, true, fixture.Input.GetProperty("duration").GetDouble(), CollectDecisions: path == Mixed));
        var r = session.RunToCompletion();
        var frames = session.Frames.Select(SerializeFrame).ToArray();
        var samples = new[] { 0, 40, 80, 200, r.Ticks }.Concat(r.Deaths.Select(d => d.Tick))
            .Where(i => i <= r.Ticks).Distinct().Order().Select(i => frames[i]);
        var frameDigest = Sha256Hex.Hash(CanonicalJson.Encode(frames));
        var actual = new
        {
            r.Outcome, r.EndReason, r.Duration, r.PlayerKeepDestroyedAt, r.EnemyKeepDestroyedAt,
            r.PlayerSpawned, r.EnemySpawned, r.PlayerDestroyedIds, r.EnemyDestroyedIds,
            r.PlayerEndGold, r.Loot, r.Deaths, r.Diagnostics!.Sand, frameDigest, samples
        };
        if (path == Ranged) Match(fixture.Expected, actual);
        else CheckMixed(fixture.Expected, JsonSerializer.SerializeToElement(actual, Json), frames, session.Frames);
    }

    private static void CheckMixed(JsonElement frozen, JsonElement corrected, object[] frames,
        IReadOnlyList<BattleFrame> replay)
    {
        // SHA-256 of serializeFrame indices 0..990 from frozen TS builtPair(mixed, military, 41, 42, 43).
        Assert.Equal("2b879be6ee72c29f221315d22cffa905a842e01c21816fca6054e0953d9c3a6f",
            Sha256Hex.Hash(CanonicalJson.Encode(frames.Take(991).ToArray())));
        Assert.True(replay[61].Decisions.Single(d => d.Id == 1).LaneObjectiveSuppresses);
        Assert.False(replay[989].Decisions.Single(d => d.Id == 22).HqAttractionEligible);
        var guard = replay[991].Decisions.Single(d => d.Id == 22);
        Assert.True(guard.LaneObjectiveSuppresses);
        Assert.Equal(new GridCoord(33, 13), guard.Origin);
        Assert.Equal(new GridCoord(34, 13), guard.Accepted);

        // Account for every changed field explicitly. Both sides of each delta
        // are pinned, and every other field still compares directly.
        var changes = new Dictionary<string, (string Frozen, string Corrected)>
        {
            ["frameDigest"] = ("f9ac63e1a1dded43571505ac1652f6015fd561e23644cfc53b3e68ecfcf03ea2",
                "4556621fc0b2bbd6318a4a4a4d545233b84c2dcd8367d4cccdca50ad07fc8f6c"),
            ["sand.successfulSteps"] = ("1290", "1297"),
            ["sand.rejectedIntentions"] = ("275", "283"),
            ["sand.stationaryBlockers"] = ("237", "245"),
            ["sand.alternativeMovements"] = ("106", "112"),
            ["sand.resolverPasses"] = ("1949", "1958"),
            ["sand.targetDeprioritizations"] = ("1", "2"),
            ["samples[6].player.units[8].x"] = ("45.5", "50.5"),
            ["samples[6].player.units[8].y"] = ("8.5", "13.5"),
            ["samples[6].player.units[8].targetX"] = ("46", "50"),
            ["samples[6].player.units[8].targetY"] = ("8", "12"),
            ["samples[6].player.units[9].x"] = ("41.5", "46.5"),
            ["samples[6].player.units[9].y"] = ("8.5", "14.5"),
            ["samples[6].player.units[9].targetY"] = ("8", "12")
        };
        Compare("", frozen, corrected);
        Assert.Empty(changes);

        void Compare(string path, JsonElement before, JsonElement after)
        {
            Assert.Equal(before.ValueKind, after.ValueKind);
            if (before.ValueKind == JsonValueKind.Object)
            {
                Assert.Equal(before.EnumerateObject().Count(), after.EnumerateObject().Count());
                foreach (var prop in before.EnumerateObject())
                    Compare(path.Length == 0 ? prop.Name : $"{path}.{prop.Name}", prop.Value, after.GetProperty(prop.Name));
            }
            else if (before.ValueKind == JsonValueKind.Array)
            {
                Assert.Equal(before.GetArrayLength(), after.GetArrayLength());
                for (int i = 0; i < before.GetArrayLength(); i++) Compare($"{path}[{i}]", before[i], after[i]);
            }
            else if (changes.Remove(path, out var delta))
                Assert.Equal(delta, (before.ToString(), after.ToString()));
            else Assert.True(CanonicalJson.CanonicalEqual(before, after), $"Unexpected difference at {path}");
        }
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
