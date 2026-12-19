using System.Globalization;
using System.Text;
using System.Text.Json;

namespace BackpackClash.Simulation.Snapshot;

/// <summary>Deterministic JSON encoding; port of <c>src/snapshot/canonical.ts</c>.</summary>
public static class CanonicalJson
{
    private const int MaxDepth = 40;

    public static string Encode(JsonElement value) => EncodeValue(value, 0);

    public static string Encode(object? value)
    {
        var json = JsonSerializer.SerializeToElement(value);
        return Encode(json);
    }

    public static bool CanonicalEqual(JsonElement left, JsonElement right) =>
        Encode(left) == Encode(right);

    private static string EncodeValue(JsonElement value, int depth)
    {
        if (depth > MaxDepth)
            throw new SnapshotValidationException("Snapshot JSON is nested too deeply.");

        switch (value.ValueKind)
        {
            case JsonValueKind.Null:
                return "null";
            case JsonValueKind.True:
                return "true";
            case JsonValueKind.False:
                return "false";
            case JsonValueKind.String:
                return JsonSerializer.Serialize(value.GetString());
            case JsonValueKind.Number:
                if (!value.TryGetDouble(out var num) || double.IsNaN(num) || double.IsInfinity(num))
                    throw new SnapshotValidationException("Snapshot JSON cannot contain NaN or Infinity.");
                if (num == 0)
                    return "0";
                return JsonSerializer.Serialize(num);
            case JsonValueKind.Array:
            {
                var list = value.EnumerateArray().ToList();
                for (var i = 0; i < list.Count; i++)
                {
                    if (list[i].ValueKind == JsonValueKind.Undefined)
                        throw new SnapshotValidationException("Snapshot JSON cannot contain a sparse array.");
                }

                return "[" + string.Join(",", list.Select(e => EncodeValue(e, depth + 1))) + "]";
            }
            case JsonValueKind.Object:
            {
                var props = value.EnumerateObject()
                    .OrderBy(p => p.Name, StringComparer.Ordinal)
                    .ToList();
                var body = string.Join(",", props.Select(p =>
                    $"{JsonSerializer.Serialize(p.Name)}:{EncodeValue(p.Value, depth + 1)}"));
                return "{" + body + "}";
            }
            default:
                throw new SnapshotValidationException("Snapshot JSON cannot contain this value.");
        }
    }
}

public sealed class SnapshotValidationException : Exception
{
    public SnapshotValidationException(string message) : base(message) { }
}