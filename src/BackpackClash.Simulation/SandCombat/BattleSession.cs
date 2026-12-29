using System.Collections.Immutable;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Influence;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;

namespace BackpackClash.Simulation.SandCombat;

/// <summary>One deterministic battle. The caller owns playback timing. Reading state never advances the battle.</summary>
public sealed class BattleSession
{
    private readonly GameConfigRoot _config;
    private readonly CombatWorld _world;
    private readonly int _maxTicks;
    private readonly bool _collectDecisions;
    private readonly double[] _gold;
    private readonly BuildingInfluence?[] _influence = new BuildingInfluence?[2];
    public BuildingInfluence? Influence(BattleSide side) => _influence[(int)side];
    private readonly FoodNetwork[] _food;
    private readonly CityState[] _cities;
    private readonly PrototypeA.SupportMap?[] _support = new PrototypeA.SupportMap?[2];
    public PrototypeA.SupportMap? SupportFor(BattleSide side) => _support[(int)side];
    public int FieldCount(BattleSide side, string siteId) =>
        _world.Units.Count(u => u.Side == side && u.Hp > 0 && u.OriginId == siteId);
    public record FighterInfo(double Hit, double StructureHit, double Reduction, string? Origin, double Interval, int? Range,
        double Speed, int Poison, bool Revived, bool LastStand, Support Gear);
    private readonly Dictionary<int, Fighter> _visible = [];
    private int _visibleTick = -1;
    public FighterInfo? FighterStats(int id)
    {
        if (_visibleTick != Tick)
        {
            _visibleTick = Tick;
            _visible.Clear();
            foreach (var unit in _world.Units) _visible[unit.Id] = unit;
        }
        if (!_visible.TryGetValue(id, out var u)) return null;
        return new(u.Damage * u.Kit.UnitHit, u.Kit.BuildingDamage(u.Spec) * u.Fury, u.Reduction, u.OriginId,
            u.Spec.Interval / u.AttackSpeed, u.Spec.AttackRange, u.Spec.Speed, u.Poison, u.Revived, u.LastStand, u.Kit);
    }
    public double CycleSeconds(BattleSide side, string id)
    {
        var b = _world.Buildings.Single(s => s.Side == side && s.Id == id);
        return b.ProductionSpeed <= 0 ? double.PositiveInfinity : b.Interval / (b.ProductionSpeed * Alarm(b));
    }
    private double Alarm(Structure b) => b.Bonus.Has(Gear.Alarm) && _world.Buildings.Any(k =>
        k.Side == b.Side && k.Spec.Id == "keep" && k.Hp < k.Spec.Hp) ? 2 : 1;
    public FoodAllocation Food(BattleSide side) => _food[(int)side].Allocation;
    private readonly int[] _spawned = new int[2];
    private readonly double?[] _keepAt = new double?[2];
    private readonly bool _deferredProduction;
    private readonly List<Structure> _towers = [];
    private readonly List<int> _removed = [];
    private readonly List<UnitSpawn> _spawns = [];
    private readonly List<UnitDeath> _unitDeaths = [];
    private readonly List<BuildingDeath> _deaths = [];
    private readonly List<BattleFrame>? _frames;
    private int _nextId = 1, _deathStart, _unitDeathStart;
    private BattleFrame? _current;

    public string Seed { get; }
    public int Tick { get; private set; }
    public int PeakLivingUnits { get; private set; }
    internal int MaxTicks => _maxTicks;
    public double TickDuration => _world.Dt;
    public double Time => Tick * TickDuration;
    public BattleFrame Current => _current ??= Capture();
    public IReadOnlyList<BattleFrame> Frames { get; }
    public BattleResult? Result { get; private set; }
    public bool IsComplete => Result != null;
    public BattleDiagnostics? Diagnostics => _world.Stats is { } stats ? new(stats.Peak, stats.Snapshot()) : null;

    /// <summary>Read-only navigation masks after the latest tick (including tick zero).</summary>
    public NavigationMaskLayers LiveNavigationMasks => _world.Masks;

    public int LiveNavigationRevision => _world.Navigation.Revision;

    public AssembledBattlefield BattlefieldField => _world.Field;

    internal CombatWorld World => _world;

    public BattleDecision? FindDecision(int unitId)
    {
        foreach (var decision in Current.Decisions)
        {
            if (decision.Id == unitId) return decision;
        }

        return null;
    }

    public BattleSession(PreparedBattle battle, BattleOptions? options = null)
    {
        var combatRules = battle.Prepared.Procedural.Battlefield.CombatRules;
        if (!CombatRulesFeatures.Supported(combatRules))
            throw new ArgumentException("BattleSession requires supported full-map sand movement rules.", nameof(battle));
        _deferredProduction = CombatRulesFeatures.SpawnProtectionAndDeferredProduction(combatRules);
        Seed = battle.Seed;
        _config = battle.Config;
        _gold = [battle.Cities[0].Gold, battle.Cities[1].Gold];
        var buildings = new List<Structure>();
        for (int side = 0; side < 2; side++)
        for (int i = 0; i < battle.Buildings[side].Count; i++)
        {
            var placed = battle.Cities[side].Buildings[i];
            var projected = battle.Buildings[side][i];
            var spec = Armies.EffectiveBuilding(_config, battle.Cities[side], placed);
            buildings.Add(new(projected.Id, (BattleSide)side, spec,
                projected.Cells, projected.Output, placed.Scarred));
        }
        _world = new(battle.Battlefield, TerrainTableRuntime.FromConfig(battle.Prepared.Procedural),
            _config.Fight, [.. buildings], options?.Diagnostics == true, _deferredProduction,
            CombatRulesFeatures.ReliableDeployment(combatRules), _config.IsClash);
        _cities = [.. battle.Cities];
        _food = [battle.Food(BattleSide.Player), battle.Food(BattleSide.Enemy)];
        RefreshProduction(BattleSide.Player);
        RefreshProduction(BattleSide.Enemy);
        // Positive Math.round in the reference rounds half-ticks upwards.
        double duration = options?.Duration ?? _config.Fight.Duration;
        if (!double.IsFinite(duration)) throw new ArgumentOutOfRangeException(nameof(options));
        _maxTicks = checked((int)Math.Max(0, Math.Round(duration / TickDuration, MidpointRounding.AwayFromZero)));
        _collectDecisions = options?.CollectDecisions == true;
        _frames = options?.CollectReplay == true ? [] : null;
        Frames = _frames?.AsReadOnly() ?? (IReadOnlyList<BattleFrame>)Array.Empty<BattleFrame>();
        FinishIfNeeded();
        _frames?.Add(Current);
    }

    /// <summary>Returns false only when the battle was already complete.</summary>
    public bool AdvanceTick()
    {
        if (IsComplete) return false;
        Tick++;
        _current = null;
        _unitDeathStart = _unitDeaths.Count;
        _deathStart = _deaths.Count;
        _world.Attacks.Clear();
        _spawns.Clear();
        _world.RemoveDead();
        if (_config.IsBuildcraft)
            foreach (var u in _world.Units) u.Recover(TickDuration);
        Pulse();
        RecordDeaths();
        _world.RemoveDead();
        PeakLivingUnits = Math.Max(PeakLivingUnits, _world.Units.Count);
        _world.Step(Tick);
        _world.ApplyStrikes();
        RecordDeaths();
        DestroyBuildings();
        FinishIfNeeded();
        _frames?.Add(Current);
        return true;
    }

    public BattleResult RunToCompletion()
    {
        while (AdvanceTick()) { }
        return Result!;
    }

    private void Pulse()
    {
        // Economy and military pulses are interleaved in placement order.
        // Towers must wait until both armies have finished spawning.
        _towers.Clear();
        foreach (var b in _world.Buildings)
        {
            if (!b.Alive) continue;
            if (b.Spec.IsMilitary && b.ProductionSpeed > 0 && b.Bonus.Signals > 0 &&
                (Tick == (int)Math.Round(12 / TickDuration) || Tick == (int)Math.Round(24 / TickDuration)))
                b.Queue += b.Bonus.Signals;
            bool spawned = false;
            bool waiting = _deferredProduction && b.Spec.IsMilitary && b.SpawnReady;
            if (b.Interval > 0 && b.ProductionSpeed > 0 && !waiting &&
                (b.Cooldown -= TickDuration * b.ProductionSpeed * Alarm(b)) <= 0)
            {
                b.Cooldown += b.Interval;
                if (b.Spec.IsTower) _towers.Add(b);
                else if (b.GoldPulse is double gold)
                    _gold[(int)b.Side] = GoldBalance.Add(_gold[(int)b.Side],
                        b.Scarred && !_config.IsClash ? Math.Floor(gold * _config.ScarYield) : gold);
                else if (b.Spec.IsMilitary)
                {
                    if (_deferredProduction) EarnSpawnCycle(b);
                    else spawned = TrySpawn(b, false);
                }
            }
            if (_deferredProduction && b.Spec.IsMilitary && b.Charge >= 1)
                spawned = TrySpawn(b, false);
            if (!spawned && b.Queue > 0) TrySpawn(b, true);
        }
        foreach (var tower in _towers)
            _world.FireTower(tower, _config.FightTowerNeutralReach, _config.ScarYield, _config.IsBuildcraft);
    }

    private bool TrySpawn(Structure b, bool prepaid)
    {
        if (b.Output is not { } output) return false;
        // The current catalogue has a single occupied cell per unit.
        return TrySpawn(b, prepaid, [output.Cell]);
    }

    private void EarnSpawnCycle(Structure b)
    {
        int side = (int)b.Side;
        double cost = _config.Food == null ? b.Spec.Upkeep ?? 0 : 0;
        if (_gold[side] < cost || b.Charge >= 1) return;
        b.Charge += b.Scarred && !_config.IsClash ? _config.ScarYield : 1;
        if (b.Charge < 1) return;
        _gold[side] -= cost;
    }

    internal bool TrySpawn(Structure b, bool prepaid, ReadOnlySpan<GridCoord> cells)
    {
        if (!b.Alive || b.Spec.Spawns is not { } kind || !_world.Free(cells) || cells[0] != b.Output?.Cell)
            return false;
        int side = (int)b.Side;
        if (prepaid)
        {
            if (b.Queue == 0) return false;
            b.Queue--;
        }
        else
        {
            if (_deferredProduction)
            {
                if (b.Charge < 1) return false;
            }
            else
            {
                double cost = _config.Food == null ? b.Spec.Upkeep ?? 0 : 0;
                if (_gold[side] < cost) return false;
                b.Charge += b.Scarred ? _config.ScarYield : 1;
                if (b.Charge < 1) return false;
                _gold[side] -= cost;
            }
            b.Charge--;
            b.Queue += b.SpawnCount - 1;
            if (++b.Waves % 3 == 0 && b.Bonus.Has(Gear.Reserves)) b.Queue++;
        }

        var spec = _config.Units[kind];
        if (_config.IsClash) spec = b.Bonus.Apply(spec);
        if (spec.AttackKind == null)
            spec = spec with { AttackKind = UnitAttackKind.Melee, AttackRange = 1,
                AcquisitionRange = spec.Role == UnitRoleKind.Ranged ? _config.Fight.RangedEngageRange : _config.Fight.EngageRange };
        var u = new Fighter(_nextId++, b.Side, spec, cells.ToArray(), _spawned[side] + 1);
        if (_config.IsClash)
        {
            u.OriginId = b.Id;
            u.Kit = b.Bonus;
            u.Reduction = b.Bonus.Reduction;
        }
        _world.Add(u);
        u.Memory.Previous = u.Cell;
        u.Memory.Excluded = !_world.Permitted(u, u.Cell);
        if (u.Memory.Excluded && _world.Stats != null) _world.Stats.ExcludedSpawns++;
        _spawned[side]++;
        _spawns.Add(new(u.Id, b.Side, kind, b.Id, u.Cell));
        return true;
    }

    private void RecordDeaths()
    {
        foreach (var u in _world.Units)
            if (u.Hp <= 0 && !u.Revive()) _unitDeaths.Add(new(u.Id, u.Side, u.Spec.Id, Tick, u.Cell));
    }

    private void DestroyBuildings()
    {
        _removed.Clear();
        for (int i = 0; i < _world.Buildings.Length; i++)
        {
            var b = _world.Buildings[i];
            if (b.Alive || !_world.Navigation.Buildings[i].Alive) continue;
            b.Hp = 0;
            if (b.Bonus.Has(Gear.LastStand))
                foreach (var u in _world.Units.Where(u => u.Side == b.Side && u.OriginId == b.Id && u.Hp > 0))
                {
                    u.LastStand = true;
                    u.Hp = Math.Min(u.Spec.Hp, u.Hp + .35 * u.Spec.Hp);
                }
            if (b.Spec.Id == "keep") _keepAt[(int)b.Side] = Time;
            _deaths.Add(new(b.Id, b.Side, b.Spec.Id, Tick));
            _removed.Add(i);
        }
        if (_removed.Count == 0) return;
        _world.RemoveBuildings(_removed);
        // The simultaneous strike batch has settled. Update before capture and the next pulse.
        if (_config.Influences.IsEmpty && _config.Food == null) return;
        foreach (var batch in _removed.Select(i => _world.Buildings[i]).GroupBy(b => b.Side))
        {
            int side = (int)batch.Key;
            if (_config.IsClash)
            {
                var dead = batch.Select(b => b.Id).ToHashSet();
                var city = _cities[side];
                _cities[side] = city with { Buildings = city.Buildings.Where(b => !dead.Contains(b.Id)).ToArray() };
                _food[side] = FoodNetwork.ForCity(_config, _cities[side]);
                RefreshProduction(batch.Key);
                continue;
            }
            var previous = _food[side];
            _food[side] = previous.Without(batch.Select(b => b.Id).ToHashSet(StringComparer.Ordinal));
            if (!_config.Influences.IsEmpty || previous != _food[side]) RefreshProduction(batch.Key);
        }
    }

    private void RefreshProduction(BattleSide side)
    {
        var living = _world.Buildings.Where(b => b.Side == side && b.Alive);
        if (_config.IsClash)
        {
            var support = _support[(int)side] = new PrototypeA.SupportMap(_config, _cities[(int)side]);
            foreach (var b in living)
            {
                b.Bonus = support[b.Id];
                // A3 folds the family batch into Wave for both the planning preview and combat.
                b.SpawnCount = _config.IsArmies ? b.Bonus.Wave : (int)(b.Spec.SpawnCount ?? 1) * b.Bonus.Wave;
                b.GoldPulse = b.Spec.GoldPulse + b.Bonus.Gold;
                b.ProductionSpeed = PrototypeA.ClashRules.ProductionRate(_config, b.Bonus,
                    b.Spec.IsMilitary ? Food(side).Consumers[b.Id].ProductionSpeed : 1, b.Scarred);
                if (Tick == 0 && b.Bonus.Has(Gear.Rapid) && b.ProductionSpeed > 0) b.Queue += 2;
            }
        }
        else if (_config.Food != null)
            foreach (var b in living.Where(b => b.Spec.IsMilitary))
                b.ProductionSpeed = Food(side).Consumers[b.Id].ProductionSpeed;
        if (_config.Influences.IsEmpty) return;
        var space = new BuildingSpace(living.Select(b => new SpatialBuilding(b.Id, b.Spec.Id, b.Spec.Category, b.Cells)));
        var layout = _influence[(int)side] = new BuildingInfluence(_config, space);
        foreach (var b in living)
        {
            var value = layout.Value(b.Id);
            if (value?.Stat == ProductionStat.GoldPulse) b.GoldPulse = value.Final;
            if (value?.Stat == ProductionStat.SpawnCount) b.SpawnCount = (int)value.Final;
        }
    }

    private bool SustainsIdleBattle(Structure b) =>
        b is { Alive: true, Interval: > 0 } && (b.Spec.IsEco || b.Spec.IsTower ||
            b is { Spec.IsMilitary: true } && (b.ProductionSpeed > 0 || b.Queue > 0 || (_deferredProduction && b.Charge >= 1)));

    private void FinishIfNeeded()
    {
        string reason;
        if (_keepAt[0] != null || _keepAt[1] != null) reason = "keeps";
        else if ((Tick == 0 || Tick < _maxTicks) && !_world.Units.Any(u => u.Hp > 0) &&
            !_world.Buildings.Any(SustainsIdleBattle))
            reason = "armies-gone";
        else if (Tick >= _maxTicks) reason = "timeout";
        else return;

        var outcome = (_keepAt[0], _keepAt[1]) switch
        {
            (null, not null) => "win",
            (not null, null) => "loss",
            _ => "draw"
        };
        if (_config.IsClash && reason == "timeout")
        {
            double Keep(BattleSide side) => _world.Buildings.Single(b => b.Side == side && b.Spec.Id == "keep").Hp;
            var margin = Keep(BattleSide.Player) - Keep(BattleSide.Enemy);
            if (Math.Abs(margin) < 0.001)
                margin = _deaths.Count(d => d.Side == BattleSide.Enemy) - _deaths.Count(d => d.Side == BattleSide.Player);
            outcome = margin > 0 ? "win" : margin < 0 ? "loss" : "draw";
        }
        ImmutableArray<string> Destroyed(BattleSide side) =>
            [.. _world.Buildings.Where(b => b.Side == side && !b.Alive).Select(b => b.Id)];
        double loot = _world.Buildings.Where(b => b.Side == BattleSide.Enemy && !b.Alive).Sum(b => b.Spec.Loot);
        Result = new(outcome, reason, Tick, Time, _keepAt[0], _keepAt[1], _spawned[0], _spawned[1],
            Destroyed(BattleSide.Player), Destroyed(BattleSide.Enemy), [.. _deaths], [.. _unitDeaths],
            new(_gold[0], _gold[1]), loot, Diagnostics);
    }

    private BattleFrame Capture() => new(Tick, Time, _world.Navigation.Revision, new(_gold[0], _gold[1]),
        [.. _world.Units.Select(Mark)], [.. _world.Buildings.Select(b => new BattleBuilding(
            b.Id, b.Side, b.Spec.Id, b.Cells, b.Output, b.Hp, b.Spec.Hp,
            !b.Alive || b.Interval <= 0 ? 0 :
                _deferredProduction && b.SpawnReady ? 1 :
                Math.Clamp(1 - b.Cooldown / b.Interval, 0, 1), b.Charge, b.Queue))],
        [.. _spawns], [.. _unitDeaths.Skip(_unitDeathStart)], [.. _deaths.Skip(_deathStart)],
        [.. _world.Attacks], Result?.Outcome, Result?.EndReason,
        _collectDecisions ? [.. _world.Units.Select(_world.Decision)] : []);

    private static BattleUnit Mark(Fighter u)
    {
        // Unit-strike casualties appear once with their raw HP and an empty trace.
        var aim = u.Hp <= 0 ? null : u.Trace;
        var target = aim?.Cell ?? u.Cell;
        double offset = u.Hp <= 0 ? 0.5 : 0;
        return new(u.Id, u.Side, u.Spec.Id, [.. u.Cells], u.Hp, u.Spec.Hp, u.Cooldown, u.MoveAcc,
            aim == null ? "march" : aim.Value.Unit != null ? "engage" : "assault",
            aim?.Label ?? "", aim?.Key, target.X + offset, target.Y + offset, u.Moved && u.Hp > 0);
    }
}
