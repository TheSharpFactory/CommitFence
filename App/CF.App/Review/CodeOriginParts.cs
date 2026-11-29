using System;

namespace CF.App.Review;

/// <summary>
/// Where the code of a finding comes from: the kind of review, the commit its lines are of, the folder of the repository, the
/// editor found, and how a file is opened at a line.
/// </summary>
internal sealed class CodeOriginParts
{
    public ReviewKind Kind { get; init; }

    public string Commit { get; init; }

    public string RepositoryRoot { get; init; }

    public Func<string> EditorName { get; init; }

    public Action<string, int> OpenSource { get; init; }
}