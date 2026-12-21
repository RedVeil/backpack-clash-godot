using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BackpackClash.Battlefield;
using BackpackClash.Map;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using Godot;
using Vector2 = Godot.Vector2;

namespace BackpackClash.UI;

/// <summary>Headless scene driver: exercises battlefield preview layout and basic interactions.</summary>
public partial class BattlefieldPreviewLayoutCheck : Node
{
    public const string ViewportEnv = "BC_LAYOUT_VIEWPORT";
    public const string ScreenshotEnv = "BC_BATTLEFIELD_SCREENSHOT";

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
        var failures = await ExerciseAsync(repoRoot, viewportSize, tree);
        if (failures.Count > 0)
        {
            foreach (var line in failures)
                GD.PrintErr($"[battlefield-layout] {line}");
            tree.Quit(1);
            return;
        }

        GD.Print($"[battlefield-layout] Battlefield preview layout check passed at {viewportSize.X}x{viewportSize.Y}.");
        TryCaptureScreenshot();
        tree.Quit(0);
    }

    private static async System.Threading.Tasks.Task<List<string>> ExerciseAsync(
        string repoRoot,
        Vector2I viewportSize,
        SceneTree tree)
    {
        var failures = new List<string>();
        var host = new Control { Name = "BattlefieldLayoutHost" };
        BattlefieldPreviewUiLayout.ApplyFullRect(host);
        tree.Root.AddChild(host);

        var preview = FindValidPreview(repoRoot, out var failure);
        if (preview is null)
        {
            failures.Add(failure ?? "Could not prepare a battlefield for layout check.");
            host.QueueFree();
            return failures;
        }

        var controller = new BattlefieldPreviewController { Name = "LayoutBattlefieldController" };
        host.AddChild(controller);
        controller.LoadPreview(preview, new Vector2(viewportSize.X, viewportSize.Y));

        var ui = new BattlefieldPreviewUi { Name = "LayoutBattlefieldUi" };
        host.AddChild(ui);
        ui.Bind(controller);
        ui.ShowForSession(preview);
        ui.SetDebugPanelVisible(true);

        for (var i = 0; i < 4; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        failures.AddRange(BattlefieldPreviewUiLayout.Validate(ui, new Vector2(viewportSize.X, viewportSize.Y)));

        foreach (var kind in BattlefieldOverlayMasks.AllKinds)
        {
            controller.SetOverlayKind(kind);
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }

        controller.SetOverlayKind(BattlefieldOverlayKind.AdvancePermitted);
        controller.SetOverlaySide(BattleSide.Enemy);
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        if (ui.SelectedOverlay != BattlefieldOverlayKind.AdvancePermitted
            || ui.SelectedSide != BattleSide.Enemy)
            failures.Add("Overlay selector did not update to Advance permitted / Enemy.");

        controller.SetOverlayKind(BattlefieldOverlayKind.OpeningDistanceDown);
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        if (ui.SelectedOverlay != BattlefieldOverlayKind.OpeningDistanceDown)
            failures.Add("Overlay selector did not update to Opening distance down.");

        var removable = preview.Buildings.FirstOrDefault(building => !building.IsHeadquarters);
        if (removable is not null)
        {
            controller.SetDestroyMode(true);
            if (!controller.RemoveBuildingAt(removable.Cells[0].X, removable.Cells[0].Y))
                failures.Add("Preview building removal failed.");
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (preview.IsAlive(removable.Index) || preview.MaskRevision != 2)
                failures.Add("Preview removal did not update building state and mask revision.");
            if (!controller.ResetBuildings())
                failures.Add("Preview reset failed.");
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!preview.IsAlive(removable.Index) || preview.MaskRevision != 1)
                failures.Add("Preview reset did not restore original buildings and masks.");
        }

        failures.AddRange(BattlefieldPreviewUiLayout.Validate(ui, new Vector2(viewportSize.X, viewportSize.Y)));
        host.QueueFree();
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ExerciseMainPreviewFlowAsync(tree, viewportSize, failures);
        return failures;
    }

    private static async System.Threading.Tasks.Task ExerciseMainPreviewFlowAsync(
        SceneTree tree,
        Vector2I viewportSize,
        List<string> failures)
    {
        var scene = GD.Load<PackedScene>("res://scenes/Main.tscn");
        var main = scene.Instantiate<Main>();
        tree.Root.AddChild(main);
        for (var i = 0; i < 3; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        var cityMap = main.FindChild("Map", recursive: true, owned: false) as IsoMapController;
        var cityUi = main.FindChild("UI", recursive: true, owned: false) as CityBuilderUi;
        var previewController = main.FindChild("BattlefieldPreview", recursive: true, owned: false) as BattlefieldPreviewController;
        var previewUi = main.FindChild("BattlefieldPreviewUI", recursive: true, owned: false) as BattlefieldPreviewUi;
        var mirror = main.FindChild("MirrorMatchCheck", recursive: true, owned: false) as CheckBox;
        var previewButton = main.FindChild("PreviewBattlefieldButton", recursive: true, owned: false) as Button;
        if (cityMap is null || cityUi is null || previewController is null || previewUi is null
            || mirror is null || previewButton is null)
        {
            failures.Add("Main scene did not expose the battlefield preview controls.");
            main.QueueFree();
            return;
        }

        if (main.CitySession is null)
        {
            failures.Add("Main scene has no active city session.");
            main.QueueFree();
            return;
        }

        var cityFingerprintBefore = CityFingerprint(main.CitySession);
        cityMap.Camera.Position += new Vector2(37f, -21f);
        cityMap.Camera.Zoom = new Vector2(1.35f, 1.35f);
        var savedPosition = cityMap.Camera.Position;
        var savedZoom = cityMap.Camera.Zoom;
        mirror.ButtonPressed = true;
        previewButton.EmitSignal(Button.SignalName.Pressed);
        for (var i = 0; i < 3; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        if (!main.IsBattlefieldPreviewActive || previewController.Session is null)
            failures.Add("Preview Battlefield button did not enter preview mode.");
        else
        {
            if (cityMap.Visible || cityUi.Visible || !previewController.Visible || !previewUi.Visible)
                failures.Add("Preview mode did not swap city builder and battlefield visibility.");
            if (CityFingerprint(main.CitySession) != cityFingerprintBefore)
                failures.Add("Entering preview mode modified the live city run state.");

            var grid = new IsometricGrid();
            grid.MapWorldBounds(
                previewController.Session.Battlefield.Width,
                previewController.Session.Battlefield.Height,
                0,
                out var min,
                out var max);
            var viewport = new Vector2(viewportSize.X, viewportSize.Y);
            var p = previewController.Camera.Position;
            var z = previewController.Camera.Zoom.X;
            foreach (var world in new[]
                     {
                         new System.Numerics.Vector2(min.X, min.Y),
                         new System.Numerics.Vector2(max.X, min.Y),
                         new System.Numerics.Vector2(min.X, max.Y),
                         new System.Numerics.Vector2(max.X, max.Y),
                     })
            {
                var offset = IsoCameraMath.WorldToScreenOffset(world, new System.Numerics.Vector2(p.X, p.Y), z);
                var screen = new Vector2(offset.X + viewport.X * 0.5f, offset.Y + viewport.Y * 0.5f);
                if (screen.X < BattlefieldPreviewUiLayout.CameraMarginLeftPx - 1f
                    || screen.X > viewport.X - BattlefieldPreviewUiLayout.CameraMarginRightPx + 1f
                    || screen.Y < BattlefieldPreviewUiLayout.CameraMarginTopPx - 1f
                    || screen.Y > viewport.Y - BattlefieldPreviewUiLayout.CameraMarginBottomPx + 1f)
                {
                    failures.Add($"Battlefield auto-fit does not keep bounds visible at {viewportSize}: {screen}.");
                    break;
                }
            }
        }

        var backButton = previewUi.FindChild("BackButton", recursive: true, owned: false) as Button;
        if (backButton is null)
            failures.Add("Missing preview BackButton.");
        else
        {
            backButton.EmitSignal(Button.SignalName.Pressed);
            for (var i = 0; i < 3; i++)
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }

        if (main.IsBattlefieldPreviewActive || !cityMap.Visible || !cityUi.Visible
            || previewController.Visible || previewUi.Visible)
            failures.Add("Returning from preview did not restore the city builder.");
        if (!cityMap.Camera.Position.IsEqualApprox(savedPosition)
            || !cityMap.Camera.Zoom.IsEqualApprox(savedZoom))
            failures.Add("Returning from preview did not restore the city camera position and zoom.");
        if (CityFingerprint(main.CitySession) != cityFingerprintBefore)
            failures.Add("Leaving preview mode modified the live city run state.");

        main.QueueFree();
    }

    private static string CityFingerprint(MapSession session)
    {
        var city = session.Run.City;
        return string.Join("|",
            city.Gold,
            city.NextId,
            city.Territory.Map?.Terrain,
            city.Territory.Map?.Ownership,
            string.Join(";", city.Buildings.Select(building =>
                $"{building.Id}:{building.Kind}:{building.X}:{building.Y}:{building.Rot}")));
    }

    private static BattlefieldPreviewSession? FindValidPreview(string repoRoot, out string? failure)
    {
        var failures = new List<string>();
        foreach (var seed in new[] { "mulberry32-1:1", "mulberry32-1:17", "mulberry32-1:23" })
        {
            var session = MapSession.Generate(repoRoot, seed);
            var result = BattlefieldPreviewLauncher.Prepare(session.Run, mirrorMatch: false);
            if (result is BattlefieldPreviewPrepareResult.Ok ok)
            {
                failure = null;
                return ok.Session;
            }

            if (result is BattlefieldPreviewPrepareResult.Fail fail)
                failures.Add(fail.ToReadableMessage());
        }

        failure = string.Join("\n", failures);
        return null;
    }

    public static Vector2I ResolveViewportSize()
    {
        var raw = System.Environment.GetEnvironmentVariable(ViewportEnv);
        if (string.IsNullOrWhiteSpace(raw))
            return BattlefieldPreviewUiLayout.ValidationViewports[0];

        var parts = raw.Split('x', 'X');
        if (parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var width)
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var height)
            && width > 0
            && height > 0)
        {
            return new Vector2I(width, height);
        }

        return BattlefieldPreviewUiLayout.ValidationViewports[0];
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
            GD.Print("[battlefield-layout] Screenshot skipped: headless viewport has no texture.");
            return;
        }

        var image = texture.GetImage();
        if (image is null)
        {
            GD.Print("[battlefield-layout] Screenshot skipped: could not read viewport image.");
            return;
        }

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var err = image.SavePng(fullPath);
        if (err == Error.Ok)
            GD.Print($"[battlefield-layout] Screenshot saved: {fullPath}");
        else
            GD.PrintErr($"[battlefield-layout] Screenshot failed: {err}");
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
