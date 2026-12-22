using BackpackClash.Simulation.SandCombat;

namespace BackpackClash.Battlefield;

public sealed record CosmeticAttack(BattleAttack Attack, double StartedAt);

public sealed record CosmeticHitFlash(int? UnitId, string? BuildingKey, double StartedAt);

public sealed class BattlePresentationEvents
{
    private readonly List<CosmeticAttack> _attacks = [];
    private readonly List<CosmeticHitFlash> _flashes = [];
    private readonly HashSet<string> _attackKeys = [];
    private int _lastConsumedTick = -1;

    public IReadOnlyList<CosmeticAttack> ActiveAttacks => _attacks;

    public IReadOnlyList<CosmeticHitFlash> HitFlashes => _flashes;

    public void Clear()
    {
        _attacks.Clear();
        _flashes.Clear();
        _attackKeys.Clear();
        _lastConsumedTick = -1;
    }

    public void ConsumeFrame(BattleFrame frame, double nowSeconds)
    {
        if (frame.Tick <= _lastConsumedTick) return;
        _lastConsumedTick = frame.Tick;
        foreach (var attack in frame.Attacks)
        {
            var key = AttackKey(frame.Tick, attack);
            if (!_attackKeys.Add(key)) continue;
            _attacks.Add(new(attack, nowSeconds));
            if (attack.UnitId is int uid)
                _flashes.Add(new(uid, null, nowSeconds));
            if (attack.BuildingId is not null)
                _flashes.Add(new(null, BuildingKey(attack.Side, attack.BuildingId), nowSeconds));
        }

        foreach (var death in frame.UnitDeaths)
            _flashes.Add(new(death.Id, null, nowSeconds));
    }

    public void Prune(double nowSeconds, double attackLifetime = 0.35, double flashLifetime = 0.25)
    {
        _attacks.RemoveAll(a => nowSeconds - a.StartedAt > attackLifetime);
        _flashes.RemoveAll(f => nowSeconds - f.StartedAt > flashLifetime);
    }

    private static string BuildingKey(BackpackClash.Simulation.Sides.BattleSide side, string id) => $"{(int)side}:{id}";

    private static string AttackKey(int tick, BattleAttack attack) =>
        $"{tick}:{(int)attack.Side}:{attack.AttackerId}:{attack.TowerId}:{attack.UnitId}:{attack.BuildingId}:{attack.From}:{attack.To}:{attack.Damage}";
}