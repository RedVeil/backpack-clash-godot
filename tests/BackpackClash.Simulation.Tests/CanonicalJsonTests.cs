using System.Text.Json;
using BackpackClash.Simulation.Snapshot;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class CanonicalJsonTests
{
    private static readonly string ReferencePath = Path.Combine(
        AppContext.BaseDirectory,
        "Fixtures",
        "canonical-typescript-reference.json");

    [Fact]
    public void MatchesTypeScriptReferenceVectors()
    {
        var root = JsonDocument.Parse(File.ReadAllText(ReferencePath)).RootElement;
        foreach (var row in root.GetProperty("cases").EnumerateArray())
        {
            var name = row.GetProperty("name").GetString()!;
            var expected = row.GetProperty("canonical").GetString()!;
            var input = row.GetProperty("input");

            // Negative zero: JSON text has no -0; rebuild from double when named.
            var element = name == "negative_zero"
                ? JsonSerializer.SerializeToElement(-0.0)
                : input.Clone();

            var actual = CanonicalJson.Encode(element);
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void MatchesSnapshotStableObjectFromTypeScriptTest()
    {
        const string expected = """{"a":[2,{"c":true,"d":1}],"b":1}""";
        var json = """{"b":1,"a":[2,{"d":1,"c":true}]}""";
        var actual = CanonicalJson.Encode(JsonDocument.Parse(json).RootElement);
        Assert.Equal(expected, actual);
    }
}