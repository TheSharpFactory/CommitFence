using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Tests.Wire;

/// <summary>
/// The answer of dotnet msbuild -getProperty / -getItem as the tests write it, with MSBuild's own key names, kept
/// apart from the product's reader so that a wrong key on either side shows.
/// </summary>
internal sealed record MsBuildWire
{
    public MsBuildWire(Dictionary<string, string> properties, Dictionary<string, List<MsBuildItemWire>> items = null)
    {
        Properties = properties;
        Items = items;
    }

    [JsonPropertyName("Properties")]
    public Dictionary<string, string> Properties { get; init; }

    [JsonPropertyName("Items")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, List<MsBuildItemWire>> Items { get; init; }
}