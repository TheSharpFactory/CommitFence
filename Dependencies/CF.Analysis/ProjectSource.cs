using System;
using System.Collections.Generic;

namespace CF.Analysis;

/// <summary>
/// What a project is made of: the source files, the assemblies they refer to and the preprocessor symbols they are
/// read with.
/// </summary>
public sealed class ProjectSource
{
    /// <summary>
    /// The name of the project, also the name of the assembly the code is read as.
    /// </summary>
    public string Name { get; set; } = "Project";

    /// <summary>
    /// The full path of each source file of the project.
    /// </summary>
    public IReadOnlyList<string> Files { get; set; } = Array.Empty<string>();

    /// <summary>
    /// The full path of each assembly the code refers to.
    /// </summary>
    public IReadOnlyList<string> References { get; set; } = Array.Empty<string>();

    /// <summary>
    /// The preprocessor symbols the files are read with.
    /// </summary>
    public IReadOnlyList<string> Symbols { get; set; } = Array.Empty<string>();
}