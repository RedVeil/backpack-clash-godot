using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.Map;

public static class UnitVisuals
{
    public static Color TeamFill(BattleSide side) =>
        side == BattleSide.Player
            ? new Color(0.25f, 0.55f, 1.0f, 0.92f)
            : new Color(0.95f, 0.28f, 0.28f, 0.92f);

    public static void DrawUnit(
        IsometricGrid grid,
        CanvasItem target,
        double centerX,
        double centerY,
        string unitKind,
        GameConfigRoot config,
        BattleSide side,
        double hp,
        double maxHp)
    {
        var logical = grid.LogicalCenterToWorld(centerX, centerY);
        var center = new Vector2(logical.X, logical.Y);
        var fill = TeamFill(side);
        var role = UnitRoleKind.Assault;
        UnitAttackKind? attackKind = null;
        if (config.Units.TryGetValue(unitKind, out var spec))
        {
            role = spec.Role;
            attackKind = spec.AttackKind;
        }

        DrawSilhouette(target, center, role, attackKind, fill);
        if (maxHp > 0 && hp < maxHp - 0.01)
            DrawHealthBar(target, center, hp / maxHp);
    }

    private static void DrawSilhouette(
        CanvasItem target,
        Vector2 center,
        UnitRoleKind role,
        UnitAttackKind? attackKind,
        Color fill)
    {
        const float s = 10f;
        if (role == UnitRoleKind.Siege)
        {
            var half = s * 0.95f;
            target.DrawRect(new Rect2(center.X - half, center.Y - half, half * 2, half * 2), fill);
        }
        else if (role == UnitRoleKind.Ranged)
        {
            target.DrawColoredPolygon(
                [center + new Vector2(0, -s), center + new Vector2(s, s), center + new Vector2(-s, s)],
                fill);
        }
        else if (role is UnitRoleKind.AntiCav or UnitRoleKind.Raid)
        {
            target.DrawColoredPolygon(
                [
                    center + new Vector2(0, -s * 0.8f),
                    center + new Vector2(s * 1.2f, 0),
                    center + new Vector2(0, s * 0.8f),
                    center + new Vector2(-s * 1.2f, 0),
                ],
                fill);
        }
        else
        {
            target.DrawCircle(center, s * 0.65f, fill);
        }

        target.DrawArc(center, s * 0.7f, 0, MathF.Tau, 24, fill.Lightened(0.35f), 1.2f);
    }

    private static void DrawHealthBar(CanvasItem target, Vector2 center, double fraction)
    {
        var w = 22f;
        var h = 4f;
        var origin = center + new Vector2(-w * 0.5f, -16f);
        target.DrawRect(new Rect2(origin.X, origin.Y, w, h), new Color(0.1f, 0.1f, 0.1f, 0.75f));
        target.DrawRect(new Rect2(origin.X, origin.Y, w * (float)Math.Clamp(fraction, 0, 1), h), new Color(0.35f, 0.9f, 0.35f, 0.95f));
    }
}