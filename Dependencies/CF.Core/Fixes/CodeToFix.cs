using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.Core.Fixes;

/// <summary>
/// What a caller gives for a fix: one file, as the caller read it, and what the fix has to leave alone.
/// </summary>
public sealed class CodeToFix
{
    /// <summary>
    /// The path of the file.
    /// </summary>
    public string Path { get; init; }

    /// <summary>
    /// The text of the file, as the caller read it.
    /// </summary>
    public string Text { get; init; }

    /// <summary>
    /// The folder of the project the file belongs to, or nothing when it is not known.
    /// </summary>
    public string ProjectFolder { get; init; }

    /// <summary>
    /// The lines of the file, counted from 1, that the fix leaves alone.
    /// </summary>
    public IReadOnlyList<int> LinesToLeaveAlone { get; init; }

    /// <summary>
    /// The other active rules, which the fix must not break.
    /// </summary>
    public IReadOnlyList<RuleDefinition> ActiveRules { get; init; }
}