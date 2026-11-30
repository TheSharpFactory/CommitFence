using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// One project compiled in memory with the analyzer of CommitFence: the facts it wrote and its closing entry, as a build of
/// the team's compiler would put them into its log.
/// </summary>
internal sealed class MeaningAnalysis
{
    public string Assembly { get; init; }

    public string TreeFolder { get; init; }

    /// <summary>
    /// The text of each source file, by its path relative to the tree.
    /// </summary>
    public IReadOnlyDictionary<string, string> Sources { get; init; }

    public Compilation Compilation { get; init; }

    public IReadOnlyList<string> Facts { get; init; }
}