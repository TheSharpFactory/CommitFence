using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Cli.Console;

/// <summary>The SARIF 2.1.0 log of one review: only the parts a review fills.</summary>
internal sealed record SarifLog(
    [property: JsonPropertyName("$schema")] string Schema,
    string Version,
    IReadOnlyList<SarifRun> Runs);