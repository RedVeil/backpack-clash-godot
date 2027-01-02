using System.Collections.Immutable;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandMovement;
using BackpackClash.Simulation.Sides;

namespace BackpackClash.Simulation.SandCombat;

internal sealed class Structure
{
    internal readonly string Id;
    internal readonly string Key;
    internal readonly BattleSide Side;
    internal readonly BuildingDefinition Spec;
    internal readonly ImmutableArray<GridCoord> Cells;
    internal readonly GridCoord[] SightCells;
    internal readonly MilitaryOutput? Output;
    internal readonly bool Scarred;
    internal readonly bool LootTarget;
    internal readonly int SumX, SumY;
    internal double Hp, Cooldown, Charge;
    internal double ProductionSpeed = 1;
    internal PrototypeA.Support Bonus = PrototypeA.Support.None;
    internal int Queue, Waves;
    internal bool SpawnReady => Charge >= 1 || Queue > 0;
    internal double? GoldPulse;
    internal int SpawnCount;
    internal bool Alive => Hp > 0;
    internal double Interval => Spec.Interval ?? 0;

    internal Structure(string id, BattleSide side, BuildingDefinition spec, IEnumerable<GridCoord> cells,
        MilitaryOutput? output = null, bool scarred = false)
    {
        Id = id;
        Key = $"b:{id}";
        Side = side;
        Spec = spec;
        GoldPulse = spec.GoldPulse;
        SpawnCount = (int)(spec.SpawnCount ?? 1);
        Cells = [.. cells];
        Output = output;
        Scarred = scarred;
        Hp = spec.Hp;
        Cooldown = Interval;
        LootTarget = spec.Id is not ("keep" or "wall") && !spec.IsTower && (spec.IsEco || spec.Loot > 0);
        SumX = Cells.Sum(c => c.X);
        SumY = Cells.Sum(c => c.Y);
        SightCells = Cells.OrderBy(CentroidDistance).ThenBy(c => c.Y)
            .ThenBy(c => side == BattleSide.Player ? c.X : -c.X).ToArray();
    }

    // Cell centres have the same half-tile offset. Keep the centroid scaled by footprint size.
    internal long CentroidDistance(GridCoord c)
    {
        long dx = (long)c.X * Cells.Length - SumX, dy = (long)c.Y * Cells.Length - SumY;
        return dx * dx + dy * dy;
    }
}

internal enum Access { Open, Temporary, Persistent }
internal readonly record struct Quiet(int Until, GridCoord Cell, Access Access);
internal readonly record struct Aim(string Key, GridCoord From, GridCoord Cell, bool Immediate,
    Fighter? Unit, Structure? Building, int Rank, Access Access, int Distance)
{
    internal string Label => Unit?.Spec.Id ?? Building!.Spec.Id;
}

internal sealed class Fighter(int id, BattleSide side, UnitDefinition spec, GridCoord[] cells, int? spawnOrder = null)
{
    internal readonly int Id = id;
    internal readonly int SpawnOrder = spawnOrder ?? id;
    internal readonly BattleSide Side = side;
    internal readonly UnitDefinition Spec = spec;
    internal readonly string Key = $"u:{id}";
    internal readonly int Forward = side == BattleSide.Player ? 1 : -1;
    internal GridCoord[] Cells = cells;
    internal GridCoord Cell => Cells[0];
    internal double Hp = spec.Hp, Cooldown = spec.Interval, MoveAcc;
    internal bool Moved;
    internal string? OriginId;
    internal double Reduction;
    internal PrototypeA.Support Kit = PrototypeA.Support.None;
    internal bool Revived, Charged, LastStand;
    internal int Poison;
    internal double PoisonLeft;
    internal double Fury => LastStand ? 1.5 : 1;
    internal double Damage => Spec.Damage * Fury;
    internal double AttackSpeed => Kit.Has(PrototypeA.Gear.Axe) && Hp < Spec.Hp * .5 ? 1.65 : 1;
    internal double Incoming(bool ranged) => (1 - Reduction) * (ranged && Kit.Has(PrototypeA.Gear.Shield) ? .55 : 1);

    internal void Recover(double dt)
    {
        if (Kit.Regen > 0 && Hp < .5 * Spec.Hp) Hp = Math.Min(.5 * Spec.Hp, Hp + dt * Kit.Regen);
        if (Poison == 0) return;
        Hp -= Math.Min(dt, PoisonLeft) * 2 * Poison;
        PoisonLeft -= dt;
        if (PoisonLeft <= 1e-8) Poison = 0;
    }

    internal bool Revive()
    {
        if (Revived || !Kit.Has(PrototypeA.Gear.Banner)) return false;
        Revived = true;
        Poison = 0;
        Hp = .35 * Spec.Hp;
        return true;
    }
    internal Aim? Trace;
    internal readonly Memory Memory = new();
    internal readonly Plan Plan = new();

    internal GridCoord[] At(GridCoord anchor)
    {
        if (anchor == Cell) return Cells;
        var result = new GridCoord[Cells.Length];
        for (int i = 0; i < Cells.Length; i++)
            result[i] = new(Cells[i].X + anchor.X - Cell.X, Cells[i].Y + anchor.Y - Cell.Y);
        return result;
    }
}

internal sealed class Memory
{
    internal GridCoord Previous;
    internal bool HasPrev, Excluded;
    internal string? PursuitKey;
    internal int FailStreak, OrdinarySteps;
    internal readonly Dictionary<string, Quiet> Quiet = [];
    internal bool RepeatedFailures => FailStreak > 0 || Quiet.Count > 0;
}

internal readonly record struct HqBand(int MinRow, int MaxRow)
{
    internal int Direction(int row) => row < MinRow ? 1 : row > MaxRow ? -1 : 0;
}

internal sealed class Plan
{
    internal readonly List<SandMovementCandidate> Candidates = new(5);
    internal readonly List<GridCoord> Steps = new(6);
    internal GridCoord Origin;
    internal Aim? Aim;
    internal string Behavior = "advance", Bypass = "none";
    internal bool Ready, Centerward, BuildingFallback;
    internal string? BattlefieldRegion;
    internal bool? HqAttractionEligible, LaneObjectiveSuppresses;
    internal int? LaneMin, LaneMax;
}
