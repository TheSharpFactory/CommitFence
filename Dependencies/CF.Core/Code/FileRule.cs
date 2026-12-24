using System;
using System.Collections.Generic;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Core.Code;

/// <summary>
/// A rule that a file of the repository itself sets for a language's tools, such as a line of an .editorconfig.
/// </summary>
public sealed class FileRule
{
    /// <summary>What both programs say of an ID that CommitFence has no title for.</summary>
    public static string UndescribedIdNote { get; } = "CommitFence has no description of this ID; check the spelling.";

    /// <summary>
    /// Creates the rule that one setting of a file gives every C# file, with no exceptions.
    /// </summary>
    /// <param name="request">The rule's id and title, the setting, and where the file sets it.</param>
    /// <returns>The rule, in the language C#, whose one place matches every C# file.</returns>
    public static FileRule ForCSharp(CSharpFileRuleRequest request)
    {
        var lines = request.Lines;

        if(lines == null)
            lines = Array.Empty<FileLine>();

        var main = new FileRulePlace("*.cs", request.Line)
        {
            Setting = request.Setting,
            State = request.State,
            Severity = request.Severity,
            Lines = lines,
            Matches = MatchesEveryFile
        };

        return new FileRule
        {
            Id = request.Id,
            Title = request.Title,
            File = request.File,
            Language = "C#",
            Main = main,
            Exceptions = Array.Empty<FileRulePlace>()
        };
    }

    /// <summary>The language as shown to the reader.</summary>
    public string Language { get; init; }

    /// <summary>
    /// Whether CommitFence has no title for this ID. A compiler ID never counts: the build always checks it.
    /// </summary>
    public bool IsUndescribed { get; init; }

    /// <summary>
    /// What to say besides the effect when <see cref="IsUndescribed" />, otherwise nothing.
    /// </summary>
    public string Note
    {
        get { return IsUndescribed ? UndescribedIdNote : null; }
    }

    /// <summary>
    /// The last setting for the language as a whole. For a rule resolved for one file, the setting that gives its
    /// severity, whose pattern may cover only some files.
    /// </summary>
    public FileRulePlace Main { get; init; }

    /// <summary>For a rule resolved for one file, the line that turns the check on; otherwise nothing.</summary>
    public FileRuleOrigin Preference { get; init; }

    /// <summary>
    /// For a rule resolved for one file, the line that gives the severity, which is <see cref="Preference" /> when its
    /// value carries it; otherwise nothing.
    /// </summary>
    public FileRuleOrigin SeveritySource { get; init; }

    /// <summary>The narrower settings in file order.</summary>
    public IReadOnlyList<FileRulePlace> Exceptions { get; init; }

    /// <summary>The main place or, when there is no main setting, the first exception.</summary>
    public FileRulePlace ListedPlace
    {
        get
        {
            if(Main != null)
                return Main;

            return Exceptions.Count > 0 ? Exceptions[0] : null;
        }
    }

    /// <summary>All places in source order.</summary>
    public IEnumerable<FileRulePlace> Places
    {
        get
        {
            if(Main == null)
                return Exceptions;

            var places = new List<FileRulePlace>(Exceptions.Count + 1);

            places.Add(Main);
            places.AddRange(Exceptions);

            return places;
        }
    }

    /// <summary>Finds the setting for a repository-relative path.</summary>
    /// <param name="path">The repository-relative path to match, using forward or back slashes.</param>
    /// <returns>The last matching exception, the main setting when it matches, or <c>null</c> when none applies.</returns>
    public FileRulePlace ForPath(string path)
    {
        var relative = path.Replace('\\', '/');

        for(var i = Exceptions.Count - 1; i >= 0; i--)
        {
            var place = Exceptions[i];

            if(place.Matches(relative))
                return place;
        }

        if(Main != null && Main.Matches(relative))
            return Main;

        return null;
    }

    /// <summary>The scope of a place in this rule.</summary>
    /// <param name="place">A place belonging to this rule.</param>
    /// <returns>A label covering all files in the rule's language when <paramref name="place"/> is the main setting of a rule that is not resolved for one file; otherwise the place's pattern.</returns>
    public string Scope(FileRulePlace place)
    {
        if(place == Main && SeveritySource == null)
            return $"all {Language} files";

        return place.Pattern;
    }

    /// <summary>The same rule, each place that is on given the effect the strictness has for its word.</summary>
    internal FileRule UnderStrictness(Strictness strictness)
    {
        var main = Main == null ? null : UnderStrictness(Main, strictness);
        var exceptions = new List<FileRulePlace>();

        foreach(var place in Exceptions)
        {
            exceptions.Add(UnderStrictness(place, strictness));
        }

        return new FileRule
        {
            Id = Id,
            Title = Title,
            File = File,
            Language = Language,
            Main = main,
            Exceptions = exceptions,
            IsUndescribed = IsUndescribed,
            Preference = Preference,
            SeveritySource = SeveritySource
        };
    }

    private static FileRulePlace UnderStrictness(FileRulePlace place, Strictness strictness)
    {
        if(place.State != FileRuleState.On)
            return place;

        var effect = strictness.EffectOf(place.Setting);

        return place with { Severity = effect, State = effect.HasValue ? FileRuleState.On : FileRuleState.Off };
    }

    /// <summary>The number of scoped overrides in words.</summary>
    public string ExceptionCount
    {
        get
        {
            return $"{Exceptions.Count} {(Exceptions.Count == 1 ? "exception" : "exceptions")}";
        }
    }

    /// <summary>The exception summaries shared by the list views.</summary>
    /// <returns>One formatted summary line per effect group in display order.</returns>
    public IEnumerable<string> ExceptionLines()
    {
        var lines = new List<string>();

        foreach(var group in ExceptionGroups())
        {
            lines.Add(DescribeGroup(group));
        }

        return lines;
    }

    /// <summary>
    /// The rule's identifier, as the file writes it.
    /// </summary>
    public string Id { get; init; }

    /// <summary>
    /// What the rule is about, or nothing when neither the language's tools nor the file say.
    /// </summary>
    public string Title { get; init; }

    /// <summary>
    /// The setting as the file writes it, without a comment.
    /// </summary>
    public string Setting
    {
        get
        {
            if(Main == null || Main.Setting == null)
                return string.Empty;

            return Main.Setting;
        }
    }

    /// <summary>
    /// Whether the build applies the rule.
    /// </summary>
    public FileRuleState State
    {
        get
        {
            if(Main == null)
                return FileRuleState.OwnDefault;

            return Main.State;
        }
    }

    /// <summary>
    /// What a breach does to a push when the rule is on: block or warn. Nothing when the rule is not on.
    /// </summary>
    public Severity? Severity
    {
        get
        {
            if(Main == null)
                return null;

            return Main.Severity;
        }
    }

    /// <summary>
    /// The file that sets the rule, as people name it.
    /// </summary>
    public string File { get; init; }

    /// <summary>
    /// The line of the file, counted from 1.
    /// </summary>
    public int? Line
    {
        get
        {
            if(Main == null)
                return null;

            return Main.Line;
        }
    }

    /// <summary>
    /// The quoted source lines of the main setting, if present.
    /// </summary>
    public IReadOnlyList<FileLine> Lines
    {
        get
        {
            if(Main == null || Main.Lines == null)
                return Array.Empty<FileLine>();

            return Main.Lines;
        }
    }

    private List<FileRuleEffectGroup> ExceptionGroups()
    {
        var groups = new List<FileRuleEffectGroup>();
        var byEffect = new Dictionary<string, FileRuleEffectGroup>(StringComparer.Ordinal);

        foreach(var place in Exceptions)
        {
            var effect = place.Effect;

            if(!byEffect.TryGetValue(effect, out var group))
            {
                group = new FileRuleEffectGroup(effect);
                byEffect[effect] = group;
                groups.Add(group);
            }

            group.Add(place);
        }

        StableSort.Sort(groups, CompareExceptionGroups);

        return groups;
    }

    private static string DescribeGroup(FileRuleEffectGroup group)
    {
        var parts = new List<string>();

        foreach(var place in group.Places)
        {
            parts.Add($"{place.Pattern}, line {place.Line}");
        }

        if(parts.Count > 1)
            parts[parts.Count - 1] = "and " + parts[parts.Count - 1];

        return $"{group.Effect} for {string.Join(", ", parts)}";
    }

    private static int CompareExceptionGroups(FileRuleEffectGroup left, FileRuleEffectGroup right)
    {
        return EffectSortRank(left.Effect).CompareTo(EffectSortRank(right.Effect));
    }

    private static int EffectSortRank(string effect)
    {
        if(string.CompareOrdinal(effect, "Blocks") == 0)
            return 0;

        if(string.CompareOrdinal(effect, "Warns") == 0)
            return 1;

        return 2;
    }

    private static bool MatchesEveryFile(string path)
    {
        return true;
    }
}