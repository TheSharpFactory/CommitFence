using System.Collections.Generic;

namespace CF.Analysis;

/// <summary>
/// What the code of one file means, as fact lines.
/// </summary>
public sealed class AnalyzedFile
{
    internal AnalyzedFile(string path, IReadOnlyList<string> facts)
    {
        Path = path;
        Facts = facts;
    }

    /// <summary>
    /// The full path of the file; null for a fragment of code, which has no file.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// One line for each fact that the code of the file states. A name the analysis could not resolve, such as a type
    /// of a package or code that a generator writes, gives no fact.
    /// </summary>
    public IReadOnlyList<string> Facts { get; }
}