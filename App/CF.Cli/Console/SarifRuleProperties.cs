using System.Text.Json.Serialization;

namespace CF.Cli.Console;

internal sealed record SarifRuleProperties
{
    public SarifRuleProperties(string source)
    {
        Source = source;
    }

    [JsonPropertyName("commitfence/source")]
    public string Source { get; }
}