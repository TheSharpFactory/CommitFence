using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CF.Core.Rules.Settings;

/// <summary>
/// The settings file as the JSON serializer fills it in. Keys it does not know are caught in UnknownKeys and refused
/// afterwards, with their place.
/// </summary>
internal sealed class SettingsFileDto
{
    [JsonPropertyName("$schema")]
    public string Schema { get; set; }

    [JsonPropertyName("requires")]
    public string Requires { get; set; }

    [JsonPropertyName("strictness")]
    public JsonElement Strictness { get; set; }

    [JsonPropertyName("extends")]
    public List<string> Extends { get; set; }

    [JsonPropertyName("excludeFolders")]
    public List<string> ExcludeFolders { get; set; }

    [JsonPropertyName("rules")]
    public List<RuleDto> Rules { get; set; }

    [JsonPropertyName("structure")]
    public StructureDto Structure { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> UnknownKeys { get; set; }
}