using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Cli.Console;

/// <summary>
/// What a review says that SARIF has no place for, namespaced so no other tool's property is taken. The properties are
/// written in the order they are declared, and one that is null is left out. A review of the unstaged changes names its
/// scope and no commit or tree, because what it read is the working folder on disk.
/// </summary>
internal sealed class SarifRunProperties
{
    [JsonPropertyName("commitfence/outcome")]
    public string Outcome { get; init; }

    [JsonPropertyName("commitfence/exitCode")]
    public int ExitCode { get; init; }

    [JsonPropertyName("commitfence/quick")]
    public bool Quick { get; init; }

    /// <summary>"unstaged" for a review of the unstaged changes of the working folder; left out for every other review.</summary>
    [JsonPropertyName("commitfence/scope")]
    public string Scope { get; init; }

    [JsonPropertyName("commitfence/commit")]
    public string Commit { get; init; }

    [JsonPropertyName("commitfence/treeReviewed")]
    public string TreeReviewed { get; init; }

    [JsonPropertyName("commitfence/baseTreeReviewed")]
    public string BaseTreeReviewed { get; init; }

    [JsonPropertyName("commitfence/summary")]
    public string Summary { get; init; }

    [JsonPropertyName("commitfence/notRun")]
    public IReadOnlyList<string> NotRun { get; init; }

    [JsonPropertyName("commitfence/coverage")]
    public SarifCoverage Coverage { get; init; }
}