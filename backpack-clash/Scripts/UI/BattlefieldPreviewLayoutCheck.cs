using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using Godot;

namespace BackpackClash.UI;

/// <summary>Headless smoke: enter battlefield preview UI wiring at common viewport sizes.</summary>
public partial class BattlefieldPreviewLayoutCheck : Node
{
    public override void _Ready() => CallDeferred(MethodName.Run);

    private async void Run()
    {
        var repoRoot = FindRepoRoot();
        var viewportSize = CityBuilderUiLayoutCheck.ResolveViewportSize();
        var tree = GetTree();
        ProjectSettings.SetSetting("display/window/size/viewport_width", viewportSize.X);
        ProjectSettings.SetSetting("display/window/size/viewport_height", viewportSize.Y);
        DisplayServer.WindowSetSize(viewportSize);
        if (tree.Root is Window window)
        {
            window.Size = viewportSize;
            window.ContentScaleSize = viewportSize;
        }

        tree.Root.Size = viewportSize;

        var host = new Control { Name = "Host" };
        CityBuilderUiLayout.ApplyFullRect(host);
        tree.Root.AddChild(host);

        var map = new IsoMapController { Name = "Map" };
        host.AddChild(map);
        var ui = new CityBuilderUi { Name = "UI" };
        host.AddChild(ui);

        for (var i = 0; i < 4; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        var session = MapSession.Generate(repoRoot, MapSession.NormalizeSeedInput(""));
        var interaction = new CityBuilderInteraction(session.Run);
        ui.Bind(map, interaction);
        ui.SetSession(session);

        if (!BattlefieldPreviewSession.TryCreate(session.Run, mirrorMatch: false, out var preview, out var error))
        {
            GD.PrintErr($"[battlefield-layout] preparation failed: {error}");
            tree.Quit(1);
            return;
        }

        map.EnterBattlefieldPreview(preview!, viewportSize, BattlefieldPreviewUiMargins.RightPanel);
        ui.EnterBattlefieldPreviewMode(preview!);

        for (var i = 0; i < 3; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        map.ExitBattlefieldPreview();
        ui.ExitBattlefieldPreviewMode();

        GD.Print($"[battlefield-layout] passed at {viewportSize.X}x{viewportSize.Y}");
        tree.Quit(0);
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
}