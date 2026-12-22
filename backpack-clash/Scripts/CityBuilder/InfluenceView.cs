using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Influence;

namespace BackpackClash.CityBuilder;

[Flags]
public enum InfluenceRole { None = 0, Provider = 1, Receiver = 2, Both = Provider | Receiver }

public sealed class InfluenceView
{
    private readonly Dictionary<string, InfluenceRole> _roles = [];
    public InfluenceInspection Inspection { get; }
    public string Summary { get; }
    public string Details { get; }
    public InfluenceRole Role(string id) => _roles.GetValueOrDefault(id);

    public InfluenceView(InfluenceInspection inspection)
    {
        Inspection = inspection;
        var lines = new List<string>();
        var id = inspection.Focus.Id;
        if (inspection.Incoming is { } own)
        {
            lines.Add($"{id}  ·  {Value(own)}");
            foreach (var m in own.Modifiers)
            {
                if (m.Applied) _roles[m.SourceId] = InfluenceRole.Provider;
                lines.Add($"From {m.SourceId}  {Describe(m)}");
            }
        }
        foreach (var target in inspection.Outgoing)
        {
            foreach (var m in target.Modifiers.Where(m => m.SourceId == id))
            {
                if (m.Applied) _roles[target.TargetId] = Role(target.TargetId) | InfluenceRole.Receiver;
                lines.Add($"To {target.TargetId}  {Describe(m)}  ·  {Value(target)}");
            }
        }
        if (lines.Count == 0) lines.Add($"{id}  ·  No active effects");
        Details = string.Join("\n", lines);
        if (lines.Count > 4) lines = [.. lines.Take(4), $"+{lines.Count - 4} more"];
        if (_roles.Count != 0) lines.Add("Amber gives  ·  Cyan receives  ·  Pink both");
        Summary = string.Join("\n", lines);
    }

    private static string Value(ProductionValue v) =>
        $"{(v.Stat == ProductionStat.GoldPulse ? "Gold/pulse" : "Units/batch")} {v.Base:0.##} → {v.Final:0.##}";

    private static string Describe(Modifier m) =>
        $"{m.Effect.Id} {(m.Effect.Stacking == Stacking.Multiplicative ? "×" : "+")}{m.Effect.Magnitude:0.##}" +
        (m.Applied ? "" : " (suppressed)");
}
