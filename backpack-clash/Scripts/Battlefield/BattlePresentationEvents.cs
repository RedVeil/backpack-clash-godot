using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;

namespace BackpackClash.Battlefield;

public sealed record CosmeticAttack(BattleAttack Attack, double StartedAt);

public sealed record CosmeticHitFlash(int? UnitId, string? BuildingKey, double StartedAt, bool IsDeath);

public sealed record CosmeticBuildingDestruction(BattleSide Side, string BuildingId, double StartedAt);

public sealed class BattlePresentationEvents
{
    private readonly List<CosmeticAttack> _attacks = [];
    private readonly List<CosmeticHitFlash> _flashes = [];
    private readonly List<CosmeticBuildingDestruction> _buildingDestructions = [];
    private int _lastConsumedTick = -1;

    public IReadOnlyList<CosmeticAttack> ActiveAttacks => _attacks;

    public IReadOnlyList<CosmeticHitFlash> HitFlashes => _flashes;

    public IReadOnlyList<CosmeticBuildingDestruction> BuildingDestructions => _buildingDestructions;

    public void Clear()
    {
        _attacks.Clear();
        _flashes.Clear();
        _buildingDestructions.Clear();
        _lastConsumedTick = -1;
    }

    public void ConsumeFrame(BattleFrame frame, double nowSeconds)
    {
        if (frame.Tick <= _lastConsumedTick) return;
        _lastConsumedTick = frame.Tick;
        foreach (var attack in frame.Attacks)
        {
            _attacks.Add(new(attack, nowSeconds));
            if (attack.UnitId is int uid)
                _flashes.Add(new(uid, null, nowSeconds, false));
            if (attack.BuildingId is not null)
            {
                var defender = Opponent(attack.Side);
                _flashes.Add(new(null, BuildingKey(defender, attack.BuildingId), nowSeconds, false));
            }
        }

        foreach (var death in frame.UnitDeaths)
            _flashes.Add(new(death.Id, null, nowSeconds, true));
        foreach (var death in frame.BuildingDeaths)
            _buildingDestructions.Add(new(death.Side, death.Id, nowSeconds));
    }

    public void Prune(
        double nowSeconds,
        double attackLifetime = 0.35,
        double flashLifetime = 0.25,
        double destructionLifetime = 0.45)
    {
        _attacks.RemoveAll(a => nowSeconds - a.StartedAt > attackLifetime);
        _flashes.RemoveAll(f => nowSeconds - f.StartedAt > flashLifetime);
        _buildingDestructions.RemoveAll(d => nowSeconds - d.StartedAt > destructionLifetime);
    }

    private static BattleSide Opponent(BattleSide attacker) =>
        attacker == BattleSide.Player ? BattleSide.Enemy : BattleSide.Player;

    public static string BuildingKey(BattleSide side, string id) => $"{(int)side}:{id}";
}