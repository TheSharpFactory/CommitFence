using System;
using System.Collections.Generic;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// How one build of a file is made: the preprocessor symbols it defines, whether it allows unsafe code and the projects it
/// references. The same file built with other settings is another build of it.
/// </summary>
internal sealed class CompileSettings
{
    /// <summary>The preprocessor symbols the build defines.</summary>
    public IReadOnlyList<string> Symbols { get; init; } = Array.Empty<string>();

    /// <summary>Whether the build allows unsafe code, as fixed-size buffers need.</summary>
    public bool AllowUnsafe { get; init; }

    /// <summary>The projects the build references.</summary>
    public IReadOnlyList<MeaningAnalysis> References { get; init; } = Array.Empty<MeaningAnalysis>();
}