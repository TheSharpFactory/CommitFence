using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Core.Code;

/// <summary>
/// What makes the rule that one setting of a file gives every C# file: the rule's id and title, the setting and its
/// state and severity, and where the file sets it.
/// </summary>
public sealed class CSharpFileRuleRequest
{
    /// <summary>The id of the rule, such as CA1822.</summary>
    public string Id { get; set; }

    /// <summary>The title of the rule.</summary>
    public string Title { get; set; }

    /// <summary>The word the file sets, such as error or warning.</summary>
    public string Setting { get; set; }

    /// <summary>Whether the setting leaves the rule on, off or at its own default.</summary>
    public FileRuleState State { get; set; }

    /// <summary>What the rule does on a push; null when it does nothing.</summary>
    public Severity? Severity { get; set; }

    /// <summary>The path of the file that sets the rule, such as .editorconfig.</summary>
    public string File { get; set; }

    /// <summary>The line of the file that sets the rule.</summary>
    public int Line { get; set; }

    /// <summary>The lines of the file around the setting; null for none.</summary>
    public IReadOnlyList<FileLine> Lines { get; set; }
}