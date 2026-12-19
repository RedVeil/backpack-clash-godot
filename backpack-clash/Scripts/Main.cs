using BackpackClash.Simulation;
using BackpackClash.Simulation.Geometry;
using Godot;

namespace BackpackClash;

public partial class Main : Node2D
{
    private const int CellPixels = 12;

    public override void _Ready()
    {
        var repoRoot = FindRepoRoot();
        var boot = SimulationHost.BootstrapFromManifest(repoRoot);
        GD.Print($"Backpack Clash simulation loaded. Grid={boot.GridSide}, fingerprint={boot.ConfigFingerprint[..16]}…");

        DrawSmokeGrid(boot.GridSide);
    }

    private static string FindRepoRoot()
    {
        var dir = ProjectSettings.GlobalizePath("res://");
        for (var i = 0; i < 6; i++)
        {
            var fixtures = Path.Combine(dir, "fixtures", "godot", "manifest.json");
            var parentFixtures = Path.Combine(dir, "..", "fixtures", "godot", "manifest.json");
            if (File.Exists(fixtures))
                return dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (File.Exists(parentFixtures))
                return Path.GetFullPath(Path.Combine(dir, ".."));
            var parent = Directory.GetParent(dir);
            if (parent is null) break;
            dir = parent.FullName;
        }

        throw new InvalidOperationException("Could not locate fixtures/godot/manifest.json relative to the Godot project.");
    }

    private void DrawSmokeGrid(int gridSide)
    {
        var drawCount = Math.Min(gridSide, 21);
        for (var y = 0; y < drawCount; y++)
        {
            for (var x = 0; x < drawCount; x++)
            {
                if (!SimulationHost.SmokeGridInBounds(gridSide, x, y))
                    continue;

                var rect = new ColorRect
                {
                    Size = new Vector2(CellPixels - 1, CellPixels - 1),
                    Position = new Vector2(x * CellPixels, y * CellPixels),
                    Color = ((x + y) % 2 == 0) ? new Color(0.2f, 0.35f, 0.25f) : new Color(0.15f, 0.28f, 0.2f),
                };
                AddChild(rect);
            }
        }

        var label = new Label
        {
            Text = $"G01 smoke grid ({drawCount}×{drawCount} of {gridSide})",
            Position = new Vector2(0, drawCount * CellPixels + 8),
        };
        AddChild(label);
    }
}