using BackpackClash.Map;
using BackpackClash.UI;
using Godot;

namespace BackpackClash;

public partial class Main : Node2D
{
    private IsoMapController _map = null!;
    private MapViewerUi _ui = null!;
    private MapSession? _session;

    public override void _Ready()
    {
        var repoRoot = FindRepoRoot();

        _map = new IsoMapController { Name = "Map" };
        AddChild(_map);

        _ui = new MapViewerUi { Name = "UI" };
        AddChild(_ui);
        _ui.Bind(_map);

        _ui.RegenerateRequested += OnRegenerate;
        _ui.ResetCameraRequested += OnResetCamera;
        _map.TileHovered += OnTileHovered;
        _map.TileSelected += OnTileSelected;

        GetViewport().SizeChanged += OnViewportResized;

        Regenerate(repoRoot, MapSession.NormalizeSeedInput(""));
    }

    public override void _Process(double delta)
    {
        if (IsUiHovered())
            _map.Overlay.SetHover(null, null);
    }

    private void OnViewportResized()
    {
        if (_session is not null)
            _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnRegenerate(string seed) => Regenerate(FindRepoRoot(), seed);

    private void Regenerate(string repoRoot, string seed)
    {
        _session = MapSession.Generate(repoRoot, seed);
        var viewport = GetViewportRect().Size;
        _map.LoadSession(_session, viewport);
        _ui.SetSession(_session);
        GD.Print($"G05a map loaded seed={seed} starting={_session.StartingTileCount} frontier={_session.FrontierCount}");
    }

    private void OnResetCamera()
    {
        if (_session is null) return;
        _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnTileHovered(bool onMap, int x, int y)
    {
        if (IsUiHovered())
        {
            _map.Overlay.SetHover(null, null);
            _ui.UpdateTileInfo(_session, 0, 0, false);
            return;
        }

        _ui.UpdateTileInfo(_session, x, y, onMap);
    }

    private void OnTileSelected(int x, int y) => _ui.UpdateTileInfo(_session, x, y, true);

    private bool IsUiHovered() => IsMapUiControl(GetViewport().GuiGetHoveredControl());

    private static bool IsMapUiControl(Control? control)
    {
        while (control is not null)
        {
            if (control.IsInGroup("map_ui")) return true;
            control = control.GetParent() as Control;
        }

        return false;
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