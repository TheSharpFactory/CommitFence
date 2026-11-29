using System;
using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Core.Code;

/// <summary>
/// A setting at one source location, including the language's path matcher. A record, because a place is copied with
/// a changed effect when strictness applies to it.
/// </summary>
public sealed record FileRulePlace
{
    /// <summary>
    /// Creates the place of the setting on one line of the file, for the paths of one pattern.
    /// </summary>
    /// <param name="pattern">The pattern of the paths the setting is for, as the file writes it.</param>
    /// <param name="line">The line of the setting in the file, from 1.</param>
    public FileRulePlace(string pattern, int line)
    {
        Pattern = pattern;
        Line = line;
    }

    /// <summary>The pattern of the paths the setting is for, as the file writes it.</summary>
    public string Pattern { get; init; }

    /// <summary>The word the file sets, such as error or none. Always set: the state on a push is read from it.</summary>
    public string Setting { get; init; }

    /// <summary>The effect of the setting on a push.</summary>
    public FileRuleState State { get; init; }

    /// <summary>What a finding of the rule does to a push; no value when the rule is off or not understood.</summary>
    public Severity? Severity { get; init; }

    /// <summary>The line of the setting in the file, from 1.</summary>
    public int Line { get; init; }

    /// <summary>The lines of the file shown around the setting; empty when there are none, never null.</summary>
    public IReadOnlyList<FileLine> Lines { get; init; }

    /// <summary>Whether a path of the repository is one the setting is for. Always set.</summary>
    public Func<string, bool> Matches { get; init; }

    /// <summary>Whether strictness switches off a rule that the file leaves on.</summary>
    public bool IsOffByStrictness
    {
        get { return State == FileRuleState.Off && StateOf(Setting) == FileRuleState.On; }
    }

    /// <summary>The effect in display form.</summary>
    public string Effect
    {
        get
        {
            switch(State)
            {
                case FileRuleState.On:
                    return Severity == Findings.Severity.Block ? "Blocks" : "Warns";
                case FileRuleState.Off:
                    return "Off";
                case FileRuleState.OwnDefault:
                    return "default";
                case FileRuleState.NotUnderstood:
                    return "not understood";
                default:
                    throw new ArgumentOutOfRangeException(nameof(State));
            }
        }
    }

    /// <summary>Classifies the word the file uses before assigning its effect on a push.</summary>
    /// <param name="setting">The word the file sets; its case does not matter, as it does not to the build.</param>
    /// <returns>On for a word that reports, Off for one that silences, OwnDefault for default, NotUnderstood otherwise.</returns>
    public static FileRuleState StateOf(string setting)
    {
        // the build reads a severity in any case, so the word is compared in lower case
        var word = setting.ToLowerInvariant();

        if(IsReportingWord(word))
            return FileRuleState.On;

        if(string.CompareOrdinal(word, "none") == 0 || string.CompareOrdinal(word, "silent") == 0)
            return FileRuleState.Off;

        if(string.CompareOrdinal(word, "default") == 0)
            return FileRuleState.OwnDefault;

        return FileRuleState.NotUnderstood;
    }

    private static bool IsReportingWord(string word)
    {
        if(string.CompareOrdinal(word, "error") == 0)
            return true;

        if(string.CompareOrdinal(word, "warning") == 0)
            return true;

        return string.CompareOrdinal(word, "suggestion") == 0;
    }
}