using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.UI;
using Godot;

namespace BackpackClash;

public partial class Main : Node2D
{
    private IsoMapController _map = null!;
    private CityBuilderUi _ui = null!;
    private CityBuilderInteraction? _interaction;
    private MapSession? _session;

    public override void _Ready()
    {
        var repoRoot = FindRepoRoot();

        _map = new IsoMapController { Name = "Map" };
        AddChild(_map);

        _ui = new CityBuilderUi { Name = "UI" };
        AddChild(_ui);

        _ui.RegenerateRequested += OnRegenerate;
        _ui.ResetCameraRequested += OnResetCamera;
        _map.TileHovered += OnTileHovered;

        GetViewport().SizeChanged += OnViewportResized;

        Regenerate(repoRoot, MapSession.NormalizeSeedInput(""));
    }

    private void OnViewportResized()
    {
        if (_session is not null)
            _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnRegenerate(string seed) => Regenerate(FindRepoRoot(), seed);

    private void Regenerate(string repoRoot, string seed)
    {
        _ui.ClearOnRegenerate();
        _session = MapSession.Generate(repoRoot, seed);
        _interaction = new CityBuilderInteraction(_session.Run);
        _map.BindInteraction(_interaction);
        if (!_ui.IsBound)
            _ui.Bind(_map, _interaction);
        else
            _ui.RebindInteraction(_interaction);
        var viewport = GetViewportRect().Size;
        _map.LoadSession(_session, viewport);
        _ui.SetSession(_session);
        GD.Print(
            $"G06a city builder loaded seed={seed} gold={(int)_session.Gold} frontier={_session.FrontierCount}");
    }

    private void OnResetCamera()
    {
        if (_session is null) return;
        _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnTileHovered(bool onMap, int x, int y) { }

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