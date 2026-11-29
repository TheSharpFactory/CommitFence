using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Cli.Console;

/// <summary>
/// What a review says that SARIF has no place for, namespaced so no other tool's property is taken. The properties are
/// written in the order they are declared, and one that is null is left out.
/// </summary>
internal sealed class SarifRunProperties
{
    [JsonPropertyName("commitfence/outcome")]
    public string Outcome { get; init; }

    [JsonPropertyName("commitfence/exitCode")]
    public int ExitCode { get; init; }

    [JsonPropertyName("commitfence/quick")]
    public bool Quick { get; init; }

    [JsonPropertyName("commitfence/commit")]
    public string Commit { get; init; }

    [JsonPropertyName("commitfence/treeReviewed")]
    public string TreeReviewed { get; init; }

    [JsonPropertyName("commitfence/baseTreeReviewed")]
    public string BaseTreeReviewed { get; init; }

    [JsonPropertyName("commitfence/leavesOutUncommittedWork")]
    public bool LeavesOutUncommittedWork { get; init; }

    [JsonPropertyName("commitfence/summary")]
    public string Summary { get; init; }

    [JsonPropertyName("commitfence/notRun")]
    public IReadOnlyList<string> NotRun { get; init; }

    [JsonPropertyName("commitfence/coverage")]
    public SarifCoverage Coverage { get; init; }
}