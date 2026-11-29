using System;
using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.App.Tests.Support;

/// <summary>
/// A review the tests are written with: its outcome, its findings, the files it covered, the text it reviewed of each file, and
/// the trees and the commit it reviewed.
/// </summary>
internal sealed class ResultSample
{
    public ReviewOutcome Outcome { get; init; }

    public IReadOnlyList<Finding> Findings { get; init; } = new List<Finding>();

    public IReadOnlyList<Coverage> Coverage { get; init; } = new List<Coverage>();

    public IReadOnlyDictionary<string, string> Sources { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public string TreeReviewed { get; init; } = string.Empty;

    public string BaseTreeReviewed { get; init; } = string.Empty;

    public string CommitReviewed { get; init; } = string.Empty;
}