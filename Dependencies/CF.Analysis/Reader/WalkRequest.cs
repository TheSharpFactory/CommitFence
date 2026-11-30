using CF.Core.Code;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Reader;

/// <summary>
/// What the walker needs to read one file together with what the compiler says it means.
/// </summary>
internal sealed class WalkRequest
{
    /// <summary>The file the artifacts belong to: its path is the path the artifacts and the findings carry; null for a fragment.</summary>
    public CodeFile File { get; init; }

    /// <summary>Where the syntax sits in the lines of the file.</summary>
    public SourceLines Lines { get; init; }

    /// <summary>What the compiler says of the file's syntax tree.</summary>
    public SemanticModel Model { get; init; }

    /// <summary>
    /// The full path the file's name and folder are read from, with forward slashes; null when
    /// the code has no file: the four properties that read the name or the folder are then not written.
    /// </summary>
    public string NamedPath { get; init; }

    /// <summary>
    /// The full path of the folder that holds the file's project file, as the caller says it; null when it is not known, and
    /// then the class property that reads the folder inside the project is not written.
    /// </summary>
    public string ProjectFolder { get; init; }

    /// <summary>Whether the const fields of other files are joined afterwards, so that a const field's answer waits for them.</summary>
    public bool JoinsConstFields { get; init; }
}