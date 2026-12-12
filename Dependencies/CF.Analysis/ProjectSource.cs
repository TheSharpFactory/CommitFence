using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis;

/// <summary>
/// What a unit of code is made of: the source files, the assemblies they refer to, the preprocessor symbols they are read
/// with and the global usings its build adds.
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
    /// The path of one more file of the project whose text the caller read earlier and gives in <see cref="CapturedText" />,
    /// or null when there is none. The file is read as a file under that path, as one of <see cref="Files" /> is, and never
    /// opened: what is on disk now, or whether anything is, does not matter.
    /// </summary>
    public string CapturedFile { get; set; }

    /// <summary>
    /// The text of <see cref="CapturedFile" />, as the caller read it.
    /// </summary>
    public string CapturedText { get; set; }

    /// <summary>
    /// The text of one more file that is not on disk, or null when there is none. The analysis names it
    /// <see cref="ProjectAnalysis.FragmentFile" />.
    /// </summary>
    public string Fragment { get; set; }

    /// <summary>
    /// How the fragment is read: as a file, or as a script, which is statements or one member on their own.
    /// </summary>
    public SourceCodeKind FragmentKind { get; set; } = SourceCodeKind.Regular;

    /// <summary>
    /// The full path of each assembly the code refers to.
    /// </summary>
    public IReadOnlyList<string> References { get; set; } = Array.Empty<string>();

    /// <summary>
    /// The preprocessor symbols the files are read with.
    /// </summary>
    public IReadOnlyList<string> Symbols { get; set; } = Array.Empty<string>();

    /// <summary>
    /// The global usings the project's build adds to every file, each one line of C#, as the SDK writes them; read as one
    /// more file of the project that is never walked, judged or counted.
    /// </summary>
    public IReadOnlyList<string> GlobalUsings { get; set; } = Array.Empty<string>();
}