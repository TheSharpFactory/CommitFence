using System.Text.Json.Serialization;

namespace CF.Cli.Console;

internal sealed record SarifRuleProperties([property: JsonPropertyName("commitfence/source")] string Source);