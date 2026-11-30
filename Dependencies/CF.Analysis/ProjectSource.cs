using System;
using System.Collections.Generic;

namespace CF.Analysis;

/// <summary>
/// What a unit of code is made of: the source files, the assemblies they refer to and the preprocessor symbols they
/// are read with.
/// </summary>
internal sealed class ProjectSource
{
    /// <summary>
    /// The name of the project, also the name of the assembly the code is read as.
    /// </summary>
    public string Name { get; set; } = "Project";

    /// <summary>
    /// The full path of each source file of the project, read from disk.
    /// </summary>
    public IReadOnlyList<string> Files { get; set; } = Array.Empty<string>();

    /// <summary>
    /// The text of one more file that is not on disk, or null when there is none. The analysis names it
    /// <see cref="ProjectAnalysis.FragmentFile" />.
    /// </summary>
    public string Fragment { get; set; }

    /// <summary>
    /// The full path of each assembly the code refers to.
    /// </summary>
    public IReadOnlyList<string> References { get; set; } = Array.Empty<string>();

    /// <summary>
    /// The preprocessor symbols the files are read with.
    /// </summary>
    public IReadOnlyList<string> Symbols { get; set; } = Array.Empty<string>();
}