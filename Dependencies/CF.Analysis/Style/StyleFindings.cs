using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Style;

/// <summary>
/// Reports the breaches of a style check that is on for a parsed file, each with the rule as that file's .editorconfig
/// chain sets it. Nothing is read from disk.
/// </summary>
internal static class StyleFindings
{
    private static string Id { get; } = "IDE2000";
    private static string Title { get; } = "Avoid multiple blank lines";
    private static string Message { get; } = "Avoid multiple blank lines.";

    /// <summary>
    /// The IDE2000 findings of a file: one for each run of blank lines, under the path given.
    /// </summary>
    /// <param name="tree">The parsed file.</param>
    /// <param name="absoluteSourcePath">The file's full path, as the option was resolved for it.</param>
    /// <param name="repositoryRoot">The repository's full path, which the named lines are told relative to.</param>
    /// <param name="option">The check as it is on for the file, or null when it is off.</param>
    public static IReadOnlyList<Finding> ForFile(SyntaxTree tree, string absoluteSourcePath, string repositoryRoot, StyleOption option)
    {
        var findings = new List<Finding>();

        if(option == null)
            return findings;

        var runs = MultipleBlankLines.Find(tree);

        if(runs.Count == 0)
            return findings;

        var rule = RuleOf(option, repositoryRoot, RelativePath(repositoryRoot, absoluteSourcePath));
        var severity = Strictness.Standard.EffectOf(option.Severity);

        foreach(var run in runs)
        {
            findings.Add(new Finding
            {
                RuleId = Id,
                Source = FindingSource.EditorConfig,
                Severity = severity.Value,
                FileSeverity = option.Severity,
                Language = "csharp",
                File = absoluteSourcePath,
                Line = run.StartLine,
                Column = run.StartColumn,
                Message = Message,
                Reach = ArtifactReach.OfSpan(run),
                ResolvedFileRule = rule
            });
        }

        return findings;
    }

    /// <summary>
    /// The rule as it holds for this one file: its place is the line that gives the severity, for the repository-relative
    /// path alone.
    /// </summary>
    private static FileRule RuleOf(StyleOption option, string repositoryRoot, string relativePath)
    {
        var preference = OriginOf(option.Preference, repositoryRoot);
        var severity = option.SeveritySource == option.Preference ? preference : OriginOf(option.SeveritySource, repositoryRoot);
        var place = new FileRulePlace(severity.Section, severity.Line)
        {
            Setting = option.Severity,
            State = FileRulePlace.StateOf(option.Severity),
            Lines = LinesOf(preference, severity),
            Matches = new ReviewedFilePath(relativePath).IsSameAs
        };

        return new FileRule
        {
            Id = Id,
            Title = Title,
            File = severity.File,
            Language = "C#",
            Main = place,
            Exceptions = Array.Empty<FileRulePlace>(),
            Preference = preference,
            SeveritySource = severity
        };
    }

    private static FileRuleOrigin OriginOf(StyleSetting setting, string repositoryRoot)
    {
        return new FileRuleOrigin
        {
            File = RelativePath(repositoryRoot, setting.File),
            Section = setting.Section,
            Key = setting.Key,
            Value = setting.Value,
            Line = setting.Line
        };
    }

    /// <summary>
    /// The lines of the severity's own file: its line, and the preference's line when that file holds it too. Each is
    /// written from the key and the value read, under its number in the file.
    /// </summary>
    private static List<FileLine> LinesOf(FileRuleOrigin preference, FileRuleOrigin severity)
    {
        var lines = new List<FileLine> { LineOf(severity) };

        if(preference.Line == severity.Line || string.CompareOrdinal(preference.File, severity.File) != 0)
            return lines;

        lines.Insert(preference.Line < severity.Line ? 0 : 1, LineOf(preference));

        return lines;
    }

    private static FileLine LineOf(FileRuleOrigin origin)
    {
        return new FileLine(origin.Line, origin.Key + " = " + origin.Value);
    }

    private static string RelativePath(string repositoryRoot, string path)
    {
        return Path.GetRelativePath(repositoryRoot, path).Replace('\\', '/');
    }
}