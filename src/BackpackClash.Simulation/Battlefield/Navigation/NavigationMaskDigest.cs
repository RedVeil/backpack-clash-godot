using System.Text.Json;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.Battlefield.Navigation;

public static class NavigationMaskDigest
{
    public static string Compute(NavigationMaskLayers masks) =>
        Sha256Hex.Hash(CanonicalJson.Encode(SerializeWithoutDigest(masks)));

    public static JsonElement SerializeWithoutDigest(NavigationMaskLayers masks)
    {
        var payload = new Dictionary<string, object?>
        {
            ["revision"] = masks.Revision,
            ["physicalBlocked"] = masks.PhysicalBlocked.Select(v => (int)v).ToArray(),
            ["enclosed"] = masks.Enclosed.Select(v => (int)v).ToArray(),
            ["generalStrategicExclusion"] = masks.GeneralStrategicExclusion.Select(v => (int)v).ToArray(),
            ["generalNavigable"] = masks.GeneralNavigable.Select(v => (int)v).ToArray(),
            ["sides"] = masks.Sides.Select(side => new Dictionary<string, object?>
            {
                ["navigable"] = side.Navigable.Select(v => (int)v).ToArray(),
                ["friendlyBuildingBlocked"] = side.FriendlyBuildingBlocked.Select(v => (int)v).ToArray(),
                ["directionalExclusion"] = side.DirectionalExclusion.Select(v => (int)v).ToArray(),
                ["advancePermitted"] = side.AdvancePermitted.Select(v => (int)v).ToArray(),
                ["openingDistanceUp"] = side.OpeningDistanceUp.Select(v => (int)v).ToArray(),
                ["openingDistanceDown"] = side.OpeningDistanceDown.Select(v => (int)v).ToArray(),
            }).ToArray(),
        };
        return JsonSerializer.SerializeToElement(payload);
    }
}
