using System;
using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Analysis.Style;

/// <summary>
/// The style checks asked of one source file, and what they gave. It goes with the file into the walk, where the file's
/// model is open, and brings back findings only: no syntax and no model.
/// </summary>
internal sealed class StyleFileReview
{
    /// <summary>The file's full path, as the options were resolved for it.</summary>
    public string Path { get; init; }

    /// <summary>The file's own project; null when none is known.</summary>
    public ProjectContext Project { get; init; }

    /// <summary>The checks as they hold for the file.</summary>
    public StyleOptions Options { get; init; }

    /// <summary>What turns the places found into findings.</summary>
    public StyleFindings Reporter { get; init; }

    /// <summary>The findings of all the checks, in the order of the file; empty until the file is checked.</summary>
    public IReadOnlyList<Finding> Findings { get; set; } = Array.Empty<Finding>();

    /// <summary>
    /// Whether a body was left alone only because the file's model could not prove that the change keeps its meaning.
    /// </summary>
    public bool MissingBinding { get; set; }

    /// <summary>
    /// Whether a variable was left alone only because the file's model could not tell if the change keeps its type.
    /// </summary>
    public bool MissingVariableBinding { get; set; }

    /// <summary>
    /// Whether a name that breaks its naming rule was left alone only because the file's model could not tell if an interface
    /// or a base class decides it.
    /// </summary>
    public bool MissingNamingBinding { get; set; }

    /// <summary>Whether the file's text was read as a script, which no style check looks at.</summary>
    public bool IsScript { get; set; }
}