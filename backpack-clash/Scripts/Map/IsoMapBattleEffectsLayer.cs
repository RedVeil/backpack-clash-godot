using BackpackClash.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBattleEffectsLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private BattlePresentationEvents? _events;
    private BattlePlaybackSession? _session;
    private double _clock;

    public void SetEvents(BattlePresentationEvents events, BattlePlaybackSession session, double presentationClock)
    {
        _events = events;
        _session = session;
        _clock = presentationClock;
        QueueRedraw();
    }

    public void ClearBattle()
    {
        _session = null;
        _events = null;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_events is null || _session is null) return;
        var config = _session.PreparedBattle.Config;
        var frame = _session.Combat.Current;
        var units = frame.Units.ToDictionary(u => u.Id);
        var buildings = frame.Buildings.ToLookup(b => BattlePresentationEvents.BuildingKey(b.Side, b.Id));

        foreach (var attack in _events.ActiveAttacks)
            DrawAttack(attack.Attack, _clock - attack.StartedAt, config, units);

        foreach (var flash in _events.HitFlashes)
        {
            var age = _clock - flash.StartedAt;
            var lifetime = flash.IsDeath ? 0.4 : 0.25;
            var alpha = 1f - (float)Math.Clamp(age / lifetime, 0, 1);
            if (alpha <= 0f) continue;
            if (flash.UnitId is int uid && units.TryGetValue(uid, out var unit) && unit.Alive)
            {
                var center = BattleUnitPosition.LogicalCenter(unit);
                var pos = GodotCenter(_grid.LogicalCenterToWorld(center.X, center.Y));
                var color = flash.IsDeath
                    ? new Color(1f, 0.2f, 0.15f, alpha)
                    : new Color(1f, 1f, 1f, alpha * 0.85f);
                DrawCircle(pos, flash.IsDeath ? 16f : 11f, color);
            }
            else if (flash.BuildingKey is not null)
                DrawBuildingFlash(flash.BuildingKey, buildings, alpha);
        }

        foreach (var destroyed in _events.BuildingDestructions)
        {
            var age = _clock - destroyed.StartedAt;
            var alpha = 1f - (float)Math.Clamp(age / 0.45, 0, 1);
            if (alpha <= 0f) continue;
            var key = BattlePresentationEvents.BuildingKey(destroyed.Side, destroyed.BuildingId);
            DrawBuildingBurst(key, buildings, alpha);
        }
    }

    private void DrawAttack(
        BattleAttack attack,
        double age,
        GameConfigRoot config,
        Dictionary<int, BattleUnit> units)
    {
        var from = _grid.GridToWorldCenter(attack.From.X, attack.From.Y);
        var to = _grid.GridToWorldCenter(attack.To.X, attack.To.Y);
        var siege = IsSiegeAttack(attack, config, units);
        var color = attack.Kind switch
        {
            UnitAttackKind.Ranged => new Color(1f, 0.95f, 0.35f, 0.85f),
            _ => siege ? new Color(1f, 0.55f, 0.1f, 0.9f) : new Color(1f, 0.8f, 0.8f, 0.8f),
        };
        var fade = 1f - (float)Math.Clamp(age / 0.3, 0, 1);
        color.A *= fade;
        if (attack.TowerId is not null)
            color = new Color(0.7f, 0.5f, 1f, color.A);
        var fromV = new Vector2(from.X, from.Y);
        var toV = new Vector2(to.X, to.Y);
        DrawLine(fromV, toV, color, siege ? 3.5f : 2f);
        DrawCircle(toV, 5f, color with { A = color.A * 0.8f });
    }

    private static bool IsSiegeAttack(BattleAttack attack, GameConfigRoot config, Dictionary<int, BattleUnit> units)
    {
        if (attack.AttackerId is int id && units.TryGetValue(id, out var unit)
            && config.Units.TryGetValue(unit.Kind, out var spec))
            return spec.Role == UnitRoleKind.Siege;
        return false;
    }

    private void DrawBuildingFlash(string buildingKey, ILookup<string, BattleBuilding> buildings, float alpha)
    {
        foreach (var building in buildings[buildingKey])
        {
            if (building.Cells.Length == 0) continue;
            var anchor = building.Cells[0];
            var pos = GodotCenter(_grid.GridToWorldCenter(anchor.X, anchor.Y));
            DrawCircle(pos, 20f, new Color(1f, 0.45f, 0.2f, alpha * 0.75f));
        }
    }

    private void DrawBuildingBurst(string buildingKey, ILookup<string, BattleBuilding> buildings, float alpha)
    {
        foreach (var building in buildings[buildingKey])
        {
            foreach (var cell in building.Cells)
            {
                var poly = _grid.DiamondCorners(cell.X, cell.Y).Select(c => new Vector2(c.X, c.Y)).ToArray();
                DrawColoredPolygon(poly, new Color(0.9f, 0.25f, 0.1f, alpha * 0.35f));
            }
        }
    }

    private static Vector2 GodotCenter(System.Numerics.Vector2 v) => new(v.X, v.Y);
}