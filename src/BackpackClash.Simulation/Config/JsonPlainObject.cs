using System.Text.Json;

namespace BackpackClash.Simulation.Config;

internal static class JsonPlainObject
{
    public static bool IsPlainObject(JsonElement value) =>
        value.ValueKind == JsonValueKind.Object;

    public static bool IsDenseArray(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array) return false;
        var i = 0;
        foreach (var el in value.EnumerateArray())
        {
            if (el.ValueKind == JsonValueKind.Undefined) return false;
            i++;
        }
        return i == value.GetArrayLength();
    }

    public static bool HasProperty(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out _);
}