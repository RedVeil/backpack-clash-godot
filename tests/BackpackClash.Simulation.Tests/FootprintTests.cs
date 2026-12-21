using System.Collections.Concurrent;
using System.Text.Json;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class FootprintTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static IReadOnlyList<FootprintCell> Draw(params string[] rows)
    {
        var cells = new List<FootprintCell>();
        for (var y = 0; y < rows.Length; y++)
        {
            var row = rows[y];
            for (var x = 0; x < row.Length; x++)
            {
                if (row[x] == '#') cells.Add(new FootprintCell(x, y));
            }
        }
        return cells;
    }

    private static string CellKeys(IReadOnlyList<FootprintCell> cells) =>
        string.Join("|", cells.Select(c => $"{c.X},{c.Y}"));

    [Fact]
    public void RevisedCatalogueRotationsFixture_MatchesExpectedGeometry()
    {
        var fixturePath = Path.Combine(RepoRoot, "fixtures", "godot", "footprints", "revised-catalogue-rotations.json");
        var fixture = GodotFixtureLoader.ParseFixture(
            "footprints/revised-catalogue-rotations.json",
            StrictJsonParser.Parse(File.ReadAllText(fixturePath)));
        Assert.Equal("revisedGridCatalogue", fixture.Input.GetProperty("catalogue").GetString());

        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        var buildingSpecs = manifest.ConfigDocument.GetProperty("config").GetProperty("buildings");
        Assert.Equal(6, config.Config.Buildings["keep"].Footprint.W);

        foreach (var building in fixture.Expected.GetProperty("buildings").EnumerateArray())
        {
            var kind = building.GetProperty("kind").GetString()!;
            var footprint = FootprintLoader.ReadAuthored(buildingSpecs.GetProperty(kind), schema2: true);
            foreach (var rotation in building.GetProperty("rotations").EnumerateArray())
            {
                var rot = rotation.GetProperty("rot").GetInt32();
                var turned = FootprintGeometry.RotateFootprint(footprint, rot);
                Assert.Equal(rotation.GetProperty("w").GetInt32(), turned.W);
                Assert.Equal(rotation.GetProperty("h").GetInt32(), turned.H);
                Assert.Equal(
                    ExpectedCells(rotation.GetProperty("cells")),
                    turned.Cells.Select(c => new FootprintCell(c.X, c.Y)).ToList());
                AssertOutputEqual(rotation.GetProperty("output"), turned.Output);
            }
        }
    }

    [Fact]
    public void RotateFootprint_ConcurrentCalls_MatchSingleThreadedGeometry()
    {
        var fp = FootprintGeometry.CellsFootprint(Draw("#.", "#.", "##"), new OutputAnchor(1, 0, 0));
        var expected = Enumerable.Range(0, 4)
            .Select(rot => FootprintGeometry.RotateFootprint(fp, rot))
            .ToArray();

        var violations = new ConcurrentBag<string>();
        Parallel.For(0, 48, _ =>
        {
            for (var rot = 0; rot < 4; rot++)
            {
                var turned = FootprintGeometry.RotateFootprint(fp, rot);
                if (!FootprintGeometry.SameFootprint(expected[rot], turned))
                    violations.Add($"rot {rot}");
            }
        });
        Assert.Empty(violations);

        var references = new ConcurrentBag<Footprint>();
        Parallel.For(0, 48, _ => references.Add(FootprintGeometry.RotateFootprint(fp, 2)));
        Assert.Single(references.Distinct());
        Assert.True(FootprintGeometry.SameFootprint(expected[2], references.First()));
    }

    [Fact]
    public void FourQuarterTurns_RestoreEveryReferenceShape()
    {
        var shapes = new Dictionary<string, string[]>
        {
            ["rect"] = ["##", "##", "##"],
            ["elongated"] = ["####"],
            ["L"] = ["#.", "#.", "##"],
            ["T"] = ["###", ".#."],
            ["S"] = [".##", "##."],
            ["cross"] = [".#.", "###", ".#."],
            ["U"] = ["#.#", "###"],
            ["stair"] = ["#..", "##.", ".##"],
        };
        foreach (var (name, rows) in shapes)
        {
            var fp = FootprintGeometry.CellsFootprint(Draw(rows));
            var turned = fp;
            for (var i = 0; i < 4; i++) turned = FootprintGeometry.RotateFootprint(turned, 1);
            Assert.True(FootprintGeometry.SameFootprint(turned, fp), name);
        }
    }

    [Fact]
    public void RectangularFootprints_SwapDimensionsOnOddRotations()
    {
        var fp = FootprintGeometry.RectFootprint(2, 3);
        Assert.Equal((2, 3), (fp.W, fp.H));
        var once = FootprintGeometry.RotateFootprint(fp, 1);
        Assert.Equal((3, 2), (once.W, once.H));
        var twice = FootprintGeometry.RotateFootprint(fp, 2);
        Assert.Equal((2, 3), (twice.W, twice.H));
    }

    [Fact]
    public void MilitaryOutputs_RotateWithFootprint()
    {
        var l = FootprintGeometry.CellsFootprint(Draw("#.", "#.", "##"), new OutputAnchor(1, 0, 0));
        for (var rot = 0; rot < 4; rot++)
        {
            var turned = FootprintGeometry.RotateFootprint(l, rot);
            Assert.NotNull(turned.Output);
            Assert.Null(FootprintGeometry.OutputIssue(turned.Cells, OutputJson(turned.Output!.Value)));
            Assert.Equal(rot, turned.Output!.Value.Facing);
        }
    }

    [Fact]
    public void PlacedOutput_UsesWorldCoordinates()
    {
        var l = FootprintGeometry.CellsFootprint(Draw("#.", "#.", "##"), new OutputAnchor(1, 0, 0));
        var placed = FootprintGeometry.PlacedOutput(l, 1, 10, 20)!;
        var rotated = FootprintGeometry.RotateFootprint(l, 1);
        Assert.Equal(10 + rotated.Output!.Value.X, placed.Value.Cell.X);
        Assert.Equal(20 + rotated.Output.Value.Y, placed.Value.Cell.Y);
        Assert.Equal(1, placed.Value.Facing);
        Assert.Null(FootprintGeometry.PlacedOutput(FootprintGeometry.RectFootprint(2, 2), 0, 0, 0));
    }

    [Fact]
    public void CellsFootprint_OrdersDeterministicallyRegardlessOfInputOrder()
    {
        var shuffled = FootprintGeometry.CellsFootprint(
        [
            new FootprintCell(6, 5),
            new FootprintCell(5, 6),
            new FootprintCell(5, 5),
            new FootprintCell(7, 5),
        ]);
        Assert.Equal("0,0|1,0|2,0|0,1", CellKeys(shuffled.Cells));
        Assert.Equal((3, 2), (shuffled.W, shuffled.H));
    }

    [Fact]
    public void GridBoundaryAndOverlapChecks_UseOccupiedCells()
    {
        var grid = 4;
        var l = FootprintGeometry.CellsFootprint(Draw("#.", "#.", "##"));
        var inGrid = FootprintGeometry.OccupiedCells(l, 0, 0, 0);
        var outOfGrid = FootprintGeometry.OccupiedCells(l, 0, grid - 1, 0);
        Assert.Null(BuildingPlacement.FootprintIssue([], inGrid, grid));
        Assert.Equal("bounds", BuildingPlacement.FootprintIssue([], outOfGrid, grid));

        var overlapping = FootprintGeometry.OccupiedCells(FootprintGeometry.RectFootprint(1, 1), 0, 0, 0);
        var separate = FootprintGeometry.OccupiedCells(FootprintGeometry.RectFootprint(1, 1), 0, 1, 0);
        Assert.Null(BuildingPlacement.FootprintIssue(
            [new PlacedFootprintCells("a", inGrid)],
            separate,
            grid));
        Assert.Equal("overlap", BuildingPlacement.FootprintIssue(
            [new PlacedFootprintCells("a", inGrid)],
            overlapping,
            grid));

        var corner = new List<FootprintCell> { new(1, 0) };
        Assert.False(FootprintGeometry.CellsIntersect(inGrid, corner));
        Assert.True(FootprintGeometry.CellsIntersect(inGrid, overlapping));
        Assert.True(FootprintGeometry.FootprintsAdjacent(inGrid, [new FootprintCell(2, 2)]));
        Assert.False(FootprintGeometry.FootprintsAdjacent(inGrid, [new FootprintCell(2, 1)]));
    }

    [Fact]
    public void InfluenceArea_IsSortedAndOmitsEmptyBoundingCorners()
    {
        var cells = FootprintGeometry.OccupiedCells(
            FootprintGeometry.CellsFootprint(Draw("#.", "#.", "##")), 0, 10, 10);
        var area = FootprintGeometry.InfluenceArea(cells, 0);
        Assert.Equal(CellKeys(cells), CellKeys(area));
        Assert.DoesNotContain(area, c => c.X == 11 && c.Y == 10);
        Assert.Equal(area, area.OrderBy(c => c.Y).ThenBy(c => c.X).ToList());
    }

    private static List<FootprintCell> ExpectedCells(JsonElement cells) =>
        cells.EnumerateArray()
            .Select(c => new FootprintCell(c.GetProperty("x").GetInt32(), c.GetProperty("y").GetInt32()))
            .ToList();

    private static void AssertOutputEqual(JsonElement expected, OutputAnchor? actual)
    {
        if (expected.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(actual);
            return;
        }
        Assert.NotNull(actual);
        Assert.Equal(expected.GetProperty("x").GetInt32(), actual.Value.X);
        Assert.Equal(expected.GetProperty("y").GetInt32(), actual.Value.Y);
        Assert.Equal(expected.GetProperty("facing").GetInt32(), actual.Value.Facing);
    }

    private static JsonElement OutputJson(OutputAnchor anchor)
    {
        using var doc = JsonDocument.Parse(
            $$"""{"x":{{anchor.X}},"y":{{anchor.Y}},"facing":{{anchor.Facing}}}""");
        return doc.RootElement.Clone();
    }
}