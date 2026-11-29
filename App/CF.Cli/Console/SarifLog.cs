using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Cli.Console;

/// <summary>The SARIF 2.1.0 log of one review: only the parts a review fills.</summary>
internal sealed record SarifLog
{
    public SarifLog(string schema, string version, IReadOnlyList<SarifRun> runs)
    {
        Schema = schema;
        Version = version;
        Runs = runs;
    }

    [JsonPropertyName("$schema")]
    public string Schema { get; }

    public string Version { get; }

    public IReadOnlyList<SarifRun> Runs { get; }
}