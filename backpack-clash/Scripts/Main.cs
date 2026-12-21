using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.UI;
using Godot;

namespace BackpackClash;

public partial class Main : Node2D
{
    private IsoMapController _map = null!;
    private CityBuilderUi _ui = null!;
    private BattlefieldPreviewController _previewController = null!;
    private BattlefieldPreviewUi _previewUi = null!;
    private readonly BattlefieldPreviewState _previewState = new();
    private CityBuilderInteraction? _interaction;
    private MapSession? _session;
    private bool _inBattlefieldPreview;
    private Vector2 _savedCityCameraPosition;
    private Vector2 _savedCityCameraZoom = Vector2.One;

    public MapSession? CitySession => _session;
    public bool IsBattlefieldPreviewActive => _inBattlefieldPreview;

    public override void _Ready()
    {
        var repoRoot = FindRepoRoot();

        _map = new IsoMapController { Name = "Map" };
        AddChild(_map);

        _previewController = new BattlefieldPreviewController
        {
            Name = "BattlefieldPreview",
            Visible = false,
            ProcessMode = ProcessModeEnum.Disabled,
        };
        AddChild(_previewController);

        _ui = new CityBuilderUi { Name = "UI" };
        AddChild(_ui);

        _previewUi = new BattlefieldPreviewUi
        {
            Name = "BattlefieldPreviewUI",
            Visible = false,
            ProcessMode = ProcessModeEnum.Disabled,
        };
        AddChild(_previewUi);
        _previewUi.Bind(_previewController);

        _ui.RegenerateRequested += OnRegenerate;
        _ui.ResetCameraRequested += OnResetCamera;
        _ui.PreviewBattlefieldRequested += OnPreviewBattlefieldRequested;
        _previewUi.ExitRequested += OnExitBattlefieldPreview;
        _previewUi.ResetCameraRequested += OnResetPreviewCamera;
        _map.TileHovered += OnTileHovered;

        GetViewport().SizeChanged += OnViewportResized;

        Regenerate(repoRoot, MapSession.NormalizeSeedInput(""));
    }

    private void OnViewportResized()
    {
        if (_inBattlefieldPreview)
            _previewController.RefreshFrame(GetViewportRect().Size);
        else if (_session is not null)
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
        if (_inBattlefieldPreview || _session is null) return;
        _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnPreviewBattlefieldRequested(bool mirrorMatch)
    {
        if (_inBattlefieldPreview || _session is null) return;
        var result = _previewState.Enter(_session.Run, mirrorMatch);
        if (result is BattlefieldPreviewPrepareResult.Fail fail)
        {
            var message = fail.ToReadableMessage();
            _ui.ShowPreviewFailure(message);
            GD.PrintErr(message);
            return;
        }

        var session = ((BattlefieldPreviewPrepareResult.Ok)result).Session;
        _ui.ClearPreviewFeedback();
        _savedCityCameraPosition = _map.Camera.Position;
        _savedCityCameraZoom = _map.Camera.Zoom;
        _inBattlefieldPreview = true;

        _map.Visible = false;
        _map.ProcessMode = ProcessModeEnum.Disabled;
        _ui.Visible = false;
        _ui.ProcessMode = ProcessModeEnum.Disabled;

        _previewController.Visible = true;
        _previewController.ProcessMode = ProcessModeEnum.Inherit;
        _previewUi.Visible = true;
        _previewUi.ProcessMode = ProcessModeEnum.Inherit;
        _previewUi.Bind(_previewController);
        _previewController.LoadPreview(session, GetViewportRect().Size);
        _previewUi.ShowForSession(session);
        GD.Print(
            $"G07a battlefield preview loaded width={session.Battlefield.Width} height={session.Battlefield.Height} buildings={session.AliveBuildingCount}");
    }

    private void OnExitBattlefieldPreview()
    {
        if (!_inBattlefieldPreview) return;
        _previewState.Exit();
        _inBattlefieldPreview = false;

        _previewUi.Visible = false;
        _previewUi.ProcessMode = ProcessModeEnum.Disabled;
        _previewController.Visible = false;
        _previewController.ProcessMode = ProcessModeEnum.Disabled;

        _map.Visible = true;
        _map.ProcessMode = ProcessModeEnum.Inherit;
        _ui.Visible = true;
        _ui.ProcessMode = ProcessModeEnum.Inherit;
        _map.RestoreCamera(_savedCityCameraPosition, _savedCityCameraZoom);
        _map.Camera.MakeCurrent();
    }

    private void OnResetPreviewCamera()
    {
        if (!_inBattlefieldPreview) return;
        _previewController.RefreshFrame(GetViewportRect().Size);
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
