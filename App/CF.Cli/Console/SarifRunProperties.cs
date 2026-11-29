using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CF.Cli.Console;

/// <summary>What a review says that SARIF has no place for, namespaced so no other tool's property is taken.</summary>
internal sealed record SarifRunProperties(
    [property: JsonPropertyName("commitfence/outcome")] string Outcome,
    [property: JsonPropertyName("commitfence/exitCode")] int ExitCode,
    [property: JsonPropertyName("commitfence/quick")] bool Quick,
    [property: JsonPropertyName("commitfence/commit")] string Commit,
    [property: JsonPropertyName("commitfence/treeReviewed")] string TreeReviewed,
    [property: JsonPropertyName("commitfence/baseTreeReviewed")] string BaseTreeReviewed,
    [property: JsonPropertyName("commitfence/leavesOutUncommittedWork")] bool LeavesOutUncommittedWork,
    [property: JsonPropertyName("commitfence/summary")] string Summary,
    [property: JsonPropertyName("commitfence/notRun")] IReadOnlyList<string> NotRun,
    [property: JsonPropertyName("commitfence/coverage")] SarifCoverage Coverage);