using System.Text.Json;
using System.Text.Json.Serialization;

namespace CF.Core.Rules.Settings;

/// <summary>The early version check reads just the last values of the requires and extends keys, whatever their type.</summary>
internal sealed class SettingsRequirementDto
{
    [JsonPropertyName("requires")]
    public JsonElement Requires { get; set; }

    [JsonPropertyName("extends")]
    public JsonElement Extends { get; set; }
}