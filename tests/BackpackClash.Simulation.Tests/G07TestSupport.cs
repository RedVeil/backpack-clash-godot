using System.Text.Json;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Migration;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

internal static class G07TestSupport
{
    public static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    public static (GameConfigRoot Config, PreparedProceduralTerritory Prepared) LoadDev()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config")).Config;
        var procedural = ((TerritoryConfig.Procedural)config.Territory!).Details;
        return (config, ProceduralTerritoryRules.Prepare(procedural, config.Buildings));
    }

    public static GodotFixture LoadFixture(string relativePath)
    {
        var path = Path.Combine(RepoRoot, "fixtures", "godot", relativePath);
        return GodotFixtureLoader.ParseFixture(relativePath, StrictJsonParser.Parse(File.ReadAllText(path)));
    }

    public static CityState LoadCity(JsonElement city, GameConfigRoot config)
    {
        var mapEl = city.GetProperty("territory").GetProperty("map");
        var map = new FullMap(
            mapEl.GetProperty("version").GetString()!,
            mapEl.GetProperty("seed").GetString()!,
            mapEl.GetProperty("width").GetInt32(),
            mapEl.GetProperty("height").GetInt32(),
            mapEl.GetProperty("neutralWidth").GetInt32(),
            mapEl.GetProperty("terrain").GetString()!,
            mapEl.GetProperty("ownership").GetString()!,
            mapEl.GetProperty("acquired").GetInt32());
        var buildings = city.GetProperty("buildings").EnumerateArray().Select(building =>
        {
            var cells = building.GetProperty("cells").EnumerateArray()
                .Select(cell => new FootprintCell(cell.GetProperty("x").GetInt32(), cell.GetProperty("y").GetInt32()))
                .ToList();
            var bounds = BuildingPlacement.FootprintBounds(cells);
            var kind = building.GetProperty("kind").GetString()!;
            var rot = building.GetProperty("rot").GetInt32();
            var facing = BuildingPlacement.FacingAt(config.Buildings[kind].Footprint, rot, building.GetProperty("facing").GetInt32());
            return new PlacedBuilding(
                building.GetProperty("id").GetString()!,
                kind,
                building.TryGetProperty("x", out var x) ? x.GetInt32() : bounds.X,
                building.TryGetProperty("y", out var y) ? y.GetInt32() : bounds.Y,
                building.TryGetProperty("w", out var w) ? w.GetInt32() : bounds.W,
                building.TryGetProperty("h", out var h) ? h.GetInt32() : bounds.H,
                rot,
                facing,
                cells,
                building.TryGetProperty("scarred", out var scarred) && scarred.GetBoolean(),
                building.TryGetProperty("locked", out var locked) && locked.GetBoolean());
        }).ToList();
        return new CityState(
            city.GetProperty("gold").GetDouble(),
            buildings,
            city.GetProperty("nextId").GetInt32(),
            new TerritoryState(city.GetProperty("territory").GetProperty("startingTileCount").GetInt32(), [], map));
    }

    public static PreparedProceduralTerritory WithCombatRules(PreparedProceduralTerritory prepared, string combatRules) =>
        prepared with
        {
            Procedural = prepared.Procedural with
            {
                Battlefield = prepared.Procedural.Battlefield with { CombatRules = combatRules },
            },
        };

    public static PreparedBattle PrepareFixture(GodotFixture fixture)
    {
        var (config, prepared) = LoadDev();
        prepared = WithCombatRules(prepared, MigrationReference.CombatRules);
        var player = LoadCity(fixture.Input.GetProperty("player"), config);
        var enemy = LoadCity(fixture.Input.GetProperty("enemy"), config);
        var seed = fixture.Input.GetProperty("battleSeed").GetString()!;
        var result = BattlePreparation.PrepareBattle(player, enemy, config, prepared, seed);
        var ok = Assert.IsType<BattlePreparationResult.Ok>(result);
        return ok.Context;
    }

    public static FullMap PaintFullMap(
        int width,
        int height,
        int neutralWidth,
        string seed,
        Func<int, int, string> paintLocal)
    {
        var stride = width + neutralWidth;
        var terrain = new char[stride * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < stride; x++)
            terrain[y * stride + x] = TerrainKinds.MapCodeFor(paintLocal(x, y));
        var ownership = new string('1', width * height);
        return new FullMap(FullMapVersions.V2, seed, width, height, neutralWidth, new string(terrain), ownership, 0);
    }

    public static AssembledBattlefield AssemblePaintedWorld(
        int cityWidth,
        int cityHeight,
        int neutralWidth,
        Func<int, int, string> paintWorld)
    {
        var half = cityWidth + neutralWidth;
        var worldWidth = 2 * half;
        var left = PaintFullMap(cityWidth, cityHeight, neutralWidth, "mulberry32-1:1", (x, y) => paintWorld(x, y));
        var rightRegion = new CityRegion(
            Sides.BattleSide.Enemy,
            new Rect(0, 0, cityWidth, cityHeight),
            new Rect(cityWidth + 2 * neutralWidth, 0, cityWidth, cityHeight));
        var right = PaintFullMap(cityWidth, cityHeight, neutralWidth, "mulberry32-1:2", (x, y) =>
        {
            var world = BattlefieldGeometry.LocalToWorldCell(rightRegion, new GridCoord(x, y));
            return paintWorld(world.X, world.Y);
        });
        var assembled = BattlefieldAssembly.AssembleFullMapBattlefield(left, right, 128, 64);
        return Assert.IsType<BattlefieldAssemblyResult.Ok>(assembled).Battlefield;
    }

    public static void AssertByteLayer(JsonElement expected, byte[] actual)
    {
        var values = expected.EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
        Assert.Equal(values, actual);
    }

    public static void AssertShortLayer(JsonElement expected, short[] actual)
    {
        var values = expected.EnumerateArray().Select(v => (short)v.GetInt32()).ToArray();
        Assert.Equal(values, actual);
    }

    public static string CityFingerprint(CityState city) =>
        string.Join("|",
            city.Gold,
            city.NextId,
            city.Territory.Map?.Terrain,
            city.Territory.Map?.Ownership,
            string.Join(";", city.Buildings.Select(b =>
                $"{b.Id}:{b.Kind}:{b.X}:{b.Y}:{b.Rot}:{b.Facing}:{string.Join(",", b.Cells.Select(c => $"{c.X},{c.Y}"))}")));
}
