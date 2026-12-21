using System.Collections.Generic;

namespace BackpackClash.UI;

/// <summary>Shop card blurbs for kinds not yet described in simulation config.</summary>
public static class ShopBuildingDescriptions
{
    public static string TextFor(string kind) =>
        Descriptions.TryGetValue(kind, out var text) ? text : string.Empty;

    private static readonly Dictionary<string, string> Descriptions = new();
}