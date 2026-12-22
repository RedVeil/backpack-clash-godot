using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using Godot;

namespace BackpackClash.UI;

/// <summary>Headless scene driver: exercises CityBuilderUi layout at one viewport size.</summary>
public partial class CityBuilderUiLayoutCheck : Node
{
    public const string ViewportEnv = "BC_LAYOUT_VIEWPORT";
    public const string ScreenshotEnv = "BC_LAYOUT_SCREENSHOT";

    public override void _Ready()
    {
        CallDeferred(MethodName.RunChecksAsync);
    }

    private async void RunChecksAsync()
    {
        var repoRoot = FindRepoRoot();
        var viewportSize = ResolveViewportSize();
        var tree = GetTree();
        ApplyViewportSize(tree, viewportSize);

        var failures = await ExerciseLayoutAsync(repoRoot, viewportSize, tree);
        if (failures.Count > 0)
        {
            foreach (var line in failures)
                GD.PrintErr($"[layout] {line}");
            tree.Quit(1);
            return;
        }

        GD.Print($"[layout] Layout check passed at {viewportSize.X}x{viewportSize.Y}.");
        TryCaptureScreenshot();
        tree.Quit(0);
    }

    public static Vector2I ResolveViewportSize()
    {
        var raw = System.Environment.GetEnvironmentVariable(ViewportEnv);
        if (string.IsNullOrWhiteSpace(raw))
            return CityBuilderUiLayout.ValidationViewports[0];

        var parts = raw.Split('x', 'X');
        if (parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var width)
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var height)
            && width > 0
            && height > 0)
        {
            return new Vector2I(width, height);
        }

        return CityBuilderUiLayout.ValidationViewports[0];
    }

    private static async System.Threading.Tasks.Task<List<string>> ExerciseLayoutAsync(
        string repoRoot,
        Vector2I viewportSize,
        SceneTree tree)
    {
        var failures = new List<string>();
        var host = new Control { Name = "LayoutHost" };
        CityBuilderUiLayout.ApplyFullRect(host);
        tree.Root.AddChild(host);

        var ui = new CityBuilderUi { Name = "LayoutTestUi" };
        host.AddChild(ui);

        for (var i = 0; i < 4; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        var session = MapSession.Generate(repoRoot, MapSession.NormalizeSeedInput(""));
        var interaction = new CityBuilderInteraction(session.Run);
        interaction.ToggleCategory(ShopToolbarCategory.Economy);
        var map = new IsoMapController();
        host.AddChild(map);
        ui.Bind(map, interaction);
        ui.SetSession(session);

        for (var i = 0; i < 4; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        failures.AddRange(CityBuilderUiLayout.Validate(ui, viewportSize));
        host.QueueFree();
        return failures;
    }

    private static void ApplyViewportSize(SceneTree tree, Vector2I viewportSize)
    {
        ProjectSettings.SetSetting("display/window/size/viewport_width", viewportSize.X);
        ProjectSettings.SetSetting("display/window/size/viewport_height", viewportSize.Y);
        DisplayServer.WindowSetSize(viewportSize);
        if (tree.Root is Window window)
        {
            window.Size = viewportSize;
            window.ContentScaleSize = viewportSize;
        }

        tree.Root.Size = viewportSize;
    }

    private static void TryCaptureScreenshot()
    {
        var path = System.Environment.GetEnvironmentVariable(ScreenshotEnv);
        if (string.IsNullOrWhiteSpace(path)) return;

        var tree = Engine.GetMainLoop() as SceneTree;
        var viewport = tree?.Root.GetViewport();
        if (viewport is null) return;

        var texture = viewport.GetTexture();
        if (texture is null)
        {
            GD.Print("[layout] Screenshot skipped: headless viewport has no texture.");
            return;
        }

        var image = texture.GetImage();
        if (image is null)
        {
            GD.Print("[layout] Screenshot skipped: could not read viewport image.");
            return;
        }

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var err = image.SavePng(fullPath);
        if (err == Error.Ok)
            GD.Print($"[layout] Screenshot saved: {fullPath}");
        else
            GD.PrintErr($"[layout] Screenshot failed: {err}");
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

        throw new InvalidOperationException("Could not locate fixtures/godot/manifest.json.");
    }
}