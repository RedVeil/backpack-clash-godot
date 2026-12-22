using BackpackClash.Battlefield;
using BackpackClash.Simulation.SandCombat;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBattleEffectsLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private BattlePresentationEvents? _events;
    private double _clock;

    public void SetEvents(BattlePresentationEvents events, double presentationClock)
    {
        _events = events;
        _clock = presentationClock;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_events is null) return;
        foreach (var attack in _events.ActiveAttacks)
        {
            DrawAttack(attack.Attack, _clock - attack.StartedAt);
        }

        foreach (var flash in _events.HitFlashes)
        {
            var age = _clock - flash.StartedAt;
            var alpha = 1f - (float)Math.Clamp(age / 0.25, 0, 1);
            if (alpha <= 0f) continue;
            if (flash.UnitId is int id)
            {
                // Unit flashes are drawn with units; skip separate marker.
                _ = id;
            }
        }
    }

    private void DrawAttack(BattleAttack attack, double age)
    {
        var from = _grid.GridToWorldCenter(attack.From.X, attack.From.Y);
        var to = _grid.GridToWorldCenter(attack.To.X, attack.To.Y);
        var siege = attack.Damage >= 8;
        var color = attack.Kind switch
        {
            BackpackClash.Simulation.Config.UnitAttackKind.Ranged => new Color(1f, 0.95f, 0.35f, 0.85f),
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
}