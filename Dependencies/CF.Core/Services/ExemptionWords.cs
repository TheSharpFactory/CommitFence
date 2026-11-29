using System;
using CF.Core.Code;

namespace CF.Core.Services;

/// <summary>The words about one exemption that the screen and the command share.</summary>
public static class ExemptionWords
{
    /// <summary>The title of the state with no exemption.</summary>
    public static string EmptyTitle { get; } = "No exemptions";

    /// <summary>The sentence of the state with no exemption.</summary>
    public static string EmptySentence { get; } = "No line in the last commit sets a rule aside. When one has to, name the rule and say why, on the line or the line above:";

    /// <summary>The example the state with no exemption gives.</summary>
    public static string EmptyExample { get; } = "// commitfence:allow TEAM001: generated code keeps its braces";

    /// <summary>The title of a scan of a repository with no commit.</summary>
    public static string NoCommitTitle { get; } = "Nothing to scan yet";

    /// <summary>What a row says when no reason was written.</summary>
    public static string NoReason { get; } = "No reason given";

    /// <summary>The reason as the row shows it: the words written, or "No reason given".</summary>
    /// <param name="entry">The exemption to describe.</param>
    /// <returns>The supplied reason, or the standard text when none was given.</returns>
    public static string ReasonOf(ExemptionEntry entry)
    {
        return string.IsNullOrWhiteSpace(entry.Reason) ? NoReason : entry.Reason;
    }

    /// <summary>The form of a pragma or an attribute as it is written; null for the allow comment, which the row does not name.</summary>
    /// <param name="form">The exemption's source form.</param>
    /// <returns>The notation for the form, or null for an allow comment.</returns>
    public static string FormOf(ExemptionForm form)
    {
        switch(form)
        {
            case ExemptionForm.Pragma:
                return "#pragma warning disable";
            case ExemptionForm.SuppressMessage:
                return "[SuppressMessage]";
            case ExemptionForm.AllowComment:
                return null;
            default:
                throw new ArgumentOutOfRangeException(nameof(form));
        }
    }
}