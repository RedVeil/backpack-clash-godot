using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Sim;
using BackpackClash.UI;
using Godot;

namespace BackpackClash;

public partial class Main : Node2D
{
    private IsoMapController _map = null!;
    private CityBuilderUi _ui = null!;
    private CityBuilderInteraction? _interaction;
    private MapSession? _session;
    private Vector2 _savedCameraPosition;
    private Vector2 _savedCameraZoom = Vector2.One;
    private bool _inBattlefieldPreview;

    public override void _Ready()
    {
        var repoRoot = FindRepoRoot();

        _map = new IsoMapController { Name = "Map" };
        AddChild(_map);

        _ui = new CityBuilderUi { Name = "UI" };
        AddChild(_ui);

        _ui.RegenerateRequested += OnRegenerate;
        _ui.ResetCameraRequested += OnResetCamera;
        _ui.BattlefieldPreviewRequested += OnBattlefieldPreviewRequested;
        _ui.ExitBattlefieldPreviewRequested += OnExitBattlefieldPreview;
        _map.TileHovered += OnTileHovered;
        _map.BattlefieldPreviewChanged += OnBattlefieldPreviewChanged;

        GetViewport().SizeChanged += OnViewportResized;

        Regenerate(repoRoot, MapSession.NormalizeSeedInput(""));
    }

    private void OnViewportResized()
    {
        if (_inBattlefieldPreview)
        {
            _map.FrameBattlefieldPreview(
                GetViewportRect().Size,
                BattlefieldPreviewUiMargins.FrameInsets);
            return;
        }

        if (_session is not null)
            _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnRegenerate(string seed) => Regenerate(FindRepoRoot(), seed);

    private void Regenerate(string repoRoot, string seed)
    {
        if (_inBattlefieldPreview)
            LeaveBattlefieldPreview(restoreCamera: false);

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
        if (_inBattlefieldPreview)
        {
            _map.FrameBattlefieldPreview(
                GetViewportRect().Size,
                BattlefieldPreviewUiMargins.FrameInsets);
            return;
        }

        if (_session is null) return;
        _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnBattlefieldPreviewRequested(bool mirrorMatch)
    {
        if (_interaction is null) return;
        var playerRun = SyncSessionRunFromInteraction();
        var staleMapSessionBuildings = _session is null ? -1 : _session.Run.City.Buildings.Count;
        var runSnapshot = CaptureRunFingerprint(playerRun);
        _savedCameraPosition = _map.Camera.Position;
        _savedCameraZoom = _map.Camera.Zoom;

        GD.Print(
            $"[battlefield-preview] buildings interaction={playerRun.City.Buildings.Count} " +
            $"mapSession={staleMapSessionBuildings} (session syncs before prepare)");

        if (!BattlefieldPreviewSession.TryCreate(playerRun, mirrorMatch, out var preview, out var error))
        {
            _ui.SetBattlefieldStatus(error ?? "Battle preparation failed.");
            return;
        }

        var prepared = preview!.OriginalBattle.Buildings;
        GD.Print(
            $"[battlefield-preview] prepared buildings player={prepared[0].Count} enemy={prepared[1].Count} " +
            $"aliveRenderable={preview.AliveBuildingCount()}");

        _inBattlefieldPreview = true;
        _map.EnterBattlefieldPreview(
            preview,
            GetViewportRect().Size,
            BattlefieldPreviewUiMargins.FrameInsets);
        _ui.EnterBattlefieldPreviewMode(preview);

        var after = CaptureRunFingerprint(SyncSessionRunFromInteraction());
        if (!runSnapshot.Equals(after))
            GD.PrintErr("[battlefield-preview] Run state changed unexpectedly during preview entry.");

        GD.Print($"G07a battlefield preview ready {preview.Width}x{preview.Height} mirror={mirrorMatch}");
    }

    private void OnExitBattlefieldPreview() => LeaveBattlefieldPreview(restoreCamera: true);

    private void LeaveBattlefieldPreview(bool restoreCamera)
    {
        if (!_inBattlefieldPreview) return;
        _inBattlefieldPreview = false;
        _map.ExitBattlefieldPreview();
        _ui.ExitBattlefieldPreviewMode();
        if (restoreCamera)
        {
            _map.Camera.Position = _savedCameraPosition;
            _map.Camera.Zoom = _savedCameraZoom;
        }
        else if (_session is not null)
        {
            _map.RefreshFrame(_session, GetViewportRect().Size);
        }
    }

    private void OnBattlefieldPreviewChanged() => _ui.NotifyBattlefieldPreviewRefreshed();

    private void OnTileHovered(bool onMap, int x, int y) { }

    private RunState SyncSessionRunFromInteraction()
    {
        var run = _interaction!.Run;
        if (_session is not null)
            _session = _session.WithRun(run);
        return run;
    }

    private static RunFingerprint CaptureRunFingerprint(RunState run) =>
        new(run.Seed, (int)run.City.Gold, run.City.Buildings.Count, run.City.Territory.Map?.Acquired);

    private readonly record struct RunFingerprint(string Seed, int Gold, int BuildingCount, int? Acquired);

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