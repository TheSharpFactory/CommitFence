using System;
using System.Collections.Generic;

namespace CF.Core.Rules;

/// <summary>
/// The result of trying a rule on code: whether it could be done and, when it could, one verdict for each artifact of
/// the rule's type.
/// </summary>
public sealed class RuleTryResult
{
    /// <summary>
    /// Whether the rule could be tried.
    /// </summary>
    public TryStatus Status { get; init; }

    /// <summary>
    /// The verdicts, in the order the artifacts start in the code; empty unless the rule was tried.
    /// </summary>
    public IReadOnlyList<ArtifactVerdict> Verdicts { get; init; }

    /// <summary>
    /// Why the rule could not be tried; empty when it was.
    /// </summary>
    public string Reason { get; init; }

    /// <summary>
    /// The line where the code stops parsing, or nothing.
    /// </summary>
    public int? Line { get; init; }

    /// <summary>
    /// The column where the code stops parsing, or nothing.
    /// </summary>
    public int? Column { get; init; }

    /// <summary>
    /// The file the rule was tried on, by its real path relative to the folder of the settings file, with forward slashes;
    /// nothing for pasted code.
    /// </summary>
    public string File { get; init; }

    /// <summary>
    /// What the reading of the file's project could not tell, each once and as a review says it: the file, a colon and the
    /// sentence; empty when there is nothing to say.
    /// </summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// How many artifacts have this outcome.
    /// </summary>
    /// <param name="outcome">The verdict outcome to count.</param>
    /// <returns>The number of artifacts with that outcome.</returns>
    public int Count(TryOutcome outcome)
    {
        var count = 0;

        foreach(var verdict in Verdicts)
        {
            if(verdict.Outcome == outcome)
                count++;
        }

        return count;
    }
}