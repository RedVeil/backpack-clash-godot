using BackpackClash.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBattlefieldBuildingLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private BattlefieldPreviewSession? _preview;
    private BattlePlaybackSession? _battle;
    private BattleFrame? _frame;
    private int _layoutRevision = -1;
    private readonly List<(int Sort, int Side, int Index, PreparedBuilding Building)> _drawOrder = [];

    public void SetSession(BattlefieldPreviewSession session)
    {
        _battle = null;
        _frame = null;
        RebuildOrder(session);
        _preview = session;
        QueueRedraw();
    }

    public void SetBattle(BattlePlaybackSession session, BattleFrame frame)
    {
        _preview = null;
        if (_battle is null || !ReferenceEquals(_battle, session))
            RebuildOrderFromPrepared(session.PreparedBattle);
        _battle = session;
        _frame = frame;
        QueueRedraw();
    }

    private void RebuildOrder(BattlefieldPreviewSession session)
    {
        RebuildOrderFromPrepared(session.OriginalBattle);
        _layoutRevision = session.MaskManager.Revision;
    }

    private void RebuildOrderFromPrepared(PreparedBattle battle)
    {
        _drawOrder.Clear();
        for (var side = 0; side < 2; side++)
        {
            var list = battle.Buildings[side];
            for (var i = 0; i < list.Count; i++)
            {
                var building = list[i];
                var anchor = building.Cells[0];
                _drawOrder.Add((_grid.DepthSortKey(anchor.X, anchor.Y), side, i, building));
            }
        }

        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        _layoutRevision = -1;
    }

    public void ClearBattle()
    {
        _battle = null;
        _frame = null;
        _preview = null;
        _drawOrder.Clear();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_preview is not null)
            DrawPreview(_preview);
        else if (_battle is not null && _frame is not null)
            DrawBattle(_battle, _frame);
    }

    private void DrawPreview(BattlefieldPreviewSession session)
    {
        var config = session.OriginalBattle.Config;
        foreach (var (_, side, index, building) in _drawOrder)
        {
            if (!session.IsBuildingAlive(side, index)) continue;
            DrawBuilding(config, (BattleSide)side, building, session.BuildingKind(side, building.Id), 1, 1, 0, 0, null);
        }
    }

    private void DrawBattle(BattlePlaybackSession session, BattleFrame frame)
    {
        var config = session.PreparedBattle.Config;
        var states = frame.Buildings.ToLookup(b => ((int)b.Side, b.Id));
        foreach (var (_, side, _, building) in _drawOrder)
        {
            if (!states.Contains(((int)side, building.Id))) continue;
            var state = states[((int)side, building.Id)].First();
            if (!state.Alive) continue;
            DrawBuilding(
                config,
                state.Side,
                building,
                state.Kind,
                state.Hp,
                state.MaxHp,
                state.Cycle,
                state.SpawnCharge,
                state);
        }
    }

    private void DrawBuilding(
        GameConfigRoot config,
        BattleSide side,
        PreparedBuilding building,
        string kind,
        double hp,
        double maxHp,
        double cycle,
        double spawnCharge,
        BattleBuilding? state)
    {
        var fill = MapPalette.BuildingFill(kind);
        var outline = TeamOutline(side);
        var cells = building.Cells.Select(c => new FootprintCell(c.X, c.Y)).ToList();
        BuildingVisuals.DrawFootprintFill(_grid, this, cells, fill with { A = fill.A * 0.8f }, outline, 2f);
        if (building.Output is { } output && BuildingCatalog.IsMilitaryKind(config, kind))
            BuildingVisuals.DrawMilitaryOutput(_grid, this, new FootprintCell(output.Cell.X, output.Cell.Y), output.Facing, blocked: false);
        if (maxHp > 0 && hp < maxHp - 0.01)
            DrawBuildingHealth(building, hp / maxHp);
        if (state is { Cycle: > 0 } && BuildingCatalog.IsMilitaryKind(config, kind))
            DrawProductionRing(building, state.Cycle);
        if (BuildingCatalog.IsHeadquartersKind(kind) && maxHp > 0)
            DrawHqBar(building, hp / maxHp);
    }

    private void DrawBuildingHealth(PreparedBuilding building, double fraction)
    {
        var anchor = building.Cells[0];
        var c = _grid.GridToWorldCenter(anchor.X, anchor.Y);
        var center = new Vector2(c.X, c.Y);
        var w = 28f;
        var h = 4f;
        var origin = center + new Vector2(-w * 0.5f, -22f);
        DrawRect(new Rect2(origin.X, origin.Y, w, h), new Color(0.1f, 0.1f, 0.1f, 0.75f));
        DrawRect(new Rect2(origin.X, origin.Y, w * (float)Math.Clamp(fraction, 0, 1), h), new Color(0.85f, 0.3f, 0.25f, 0.95f));
    }

    private void DrawHqBar(PreparedBuilding building, double fraction)
    {
        var anchor = building.Cells[0];
        var c = _grid.GridToWorldCenter(anchor.X, anchor.Y);
        var center = new Vector2(c.X, c.Y);
        var w = 36f;
        var origin = center + new Vector2(-w * 0.5f, -28f);
        DrawRect(new Rect2(origin.X, origin.Y, w, 4f), new Color(0.1f, 0.1f, 0.1f, 0.85f));
        DrawRect(new Rect2(origin.X, origin.Y, w * (float)Math.Clamp(fraction, 0, 1), 4f), new Color(0.95f, 0.85f, 0.15f, 0.95f));
    }

    private void DrawProductionRing(PreparedBuilding building, double cycle)
    {
        var anchor = building.Cells[0];
        var c = _grid.GridToWorldCenter(anchor.X, anchor.Y);
        var center = new Vector2(c.X, c.Y);
        DrawArc(center, 18f, -MathF.PI * 0.5f, -MathF.PI * 0.5f + MathF.Tau * (float)cycle, 28,
            new Color(0.4f, 0.95f, 0.55f, 0.75f), 2.5f);
    }

    private static Color TeamOutline(BattleSide side) =>
        side == BattleSide.Player
            ? new Color(0.2f, 0.55f, 1.0f, 0.95f)
            : new Color(1.0f, 0.35f, 0.35f, 0.95f);
}