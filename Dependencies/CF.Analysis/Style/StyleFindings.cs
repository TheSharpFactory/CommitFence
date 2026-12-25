using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Style;

/// <summary>
/// Reports the breaches of the style checks that are on for a parsed file of one repository, each with the rule as that
/// file's .editorconfig chain sets it. Nothing is read from disk.
/// </summary>
internal sealed class StyleFindings
{
    private readonly string _repositoryRoot;

    /// <summary>
    /// Starts the reports of a repository's files.
    /// </summary>
    /// <param name="repositoryRoot">The repository's full path, which the named lines are told relative to.</param>
    public StyleFindings(string repositoryRoot)
    {
        ArgumentNullException.ThrowIfNull(repositoryRoot);

        _repositoryRoot = repositoryRoot;
    }

    /// <summary>
    /// The style findings of a file, under the path given.
    /// </summary>
    /// <param name="tree">The parsed file.</param>
    /// <param name="absoluteSourcePath">The file's full path, as the options were resolved for it.</param>
    /// <param name="options">The checks as they hold for the file.</param>
    /// <param name="project">The file's own project; null when none is known.</param>
    /// <returns>The findings of all the checks, in the order of the file.</returns>
    public IReadOnlyList<Finding> ForFile(SyntaxTree tree, string absoluteSourcePath, StyleOptions options, ProjectContext project)
    {
        var findings = new List<Finding>();

        if(options.MultipleBlankLines != null)
            Report(options.MultipleBlankLines, BlankLineMatches(tree), absoluteSourcePath, findings);

        if(options.NamespaceDeclaration != null)
            Report(options.NamespaceDeclaration, NamespaceDeclarations.Find(tree, options.NamespaceDeclaration, project), absoluteSourcePath, findings);

        if(options.UsingPlacement != null)
            Report(options.UsingPlacement, UsingPlacement.Find(tree, options.UsingPlacement), absoluteSourcePath, findings);

        if(options.ModifierOrder != null)
            Report(options.ModifierOrder, ModifierOrdering.Find(tree, options.ModifierOrder), absoluteSourcePath, findings);

        findings.Sort(InFileOrder);

        return findings;
    }

    // a run of blank lines is marked whole, and only a change inside it reaches it
    private static List<StyleMatch> BlankLineMatches(SyntaxTree tree)
    {
        var matches = new List<StyleMatch>();

        foreach(var run in MultipleBlankLines.Find(tree))
        {
            matches.Add(new StyleMatch(run, run));
        }

        return matches;
    }

    // no check reports one place twice, so the ID settles what the place does not
    private static int InFileOrder(Finding left, Finding right)
    {
        if(left.Line != right.Line)
            return left.Line.Value.CompareTo(right.Line.Value);

        if(left.Column != right.Column)
            return left.Column.Value.CompareTo(right.Column.Value);

        return string.CompareOrdinal(left.RuleId, right.RuleId);
    }

    private void Report(StyleOption option, IReadOnlyList<StyleMatch> matches, string absoluteSourcePath, List<Finding> findings)
    {
        if(matches.Count == 0)
            return;

        var rule = RuleOf(option, RelativePath(absoluteSourcePath));
        var severity = Strictness.Standard.EffectOf(option.Severity);
        var message = MessageOf(option.Choice);

        foreach(var match in matches)
        {
            findings.Add(new Finding
            {
                RuleId = option.Id,
                Source = FindingSource.EditorConfig,
                Severity = severity.Value,
                FileSeverity = option.Severity,
                Language = "csharp",
                File = absoluteSourcePath,
                Line = match.Location.StartLine,
                Column = match.Location.StartColumn,
                Message = message,
                Reach = ArtifactReach.OfSpan(match.Reach),
                ResolvedFileRule = rule
            });
        }
    }

    private static string TitleOf(StylePreference choice)
    {
        switch(choice)
        {
            case StylePreference.NoMultipleBlankLines:
                return "Avoid multiple blank lines";
            case StylePreference.BlockScopedNamespace:
                return "Convert to block-scoped namespace";
            case StylePreference.FileScopedNamespace:
                return "Convert to file-scoped namespace";
            case StylePreference.UsingsInsideNamespace:
                return "Place using directives inside the namespace";
            case StylePreference.UsingsOutsideNamespace:
                return "Place using directives outside the namespace";
            case StylePreference.UsingsOutsideNamespaceIgnoringAliases:
                return "Place using directives outside the namespace, except aliases";
            case StylePreference.ModifiersInOrder:
                return "Order modifiers";
            default:
                throw new ArgumentOutOfRangeException(nameof(choice), choice, null);
        }
    }

    private static string MessageOf(StylePreference choice)
    {
        switch(choice)
        {
            case StylePreference.NoMultipleBlankLines:
                return "Avoid multiple blank lines.";
            case StylePreference.BlockScopedNamespace:
                return "Declare this namespace with braces around its code.";
            case StylePreference.FileScopedNamespace:
                return "Declare this namespace for the whole file, without braces.";
            case StylePreference.UsingsInsideNamespace:
                return "Place this using directive inside the namespace.";
            case StylePreference.UsingsOutsideNamespace:
            case StylePreference.UsingsOutsideNamespaceIgnoringAliases:
                return "Place this using directive outside the namespace.";
            case StylePreference.ModifiersInOrder:
                return "Put these modifiers in the preferred order.";
            default:
                throw new ArgumentOutOfRangeException(nameof(choice), choice, null);
        }
    }

    /// <summary>
    /// The rule as it holds for this one file: its place is the line that gives the severity, for the repository-relative
    /// path alone.
    /// </summary>
    private FileRule RuleOf(StyleOption option, string relativePath)
    {
        var preference = OriginOf(option.Preference);
        var severity = option.SeveritySource == option.Preference ? preference : OriginOf(option.SeveritySource);
        var place = new FileRulePlace(severity.Section, severity.Line)
        {
            Setting = option.Severity,
            State = FileRulePlace.StateOf(option.Severity),
            Lines = LinesOf(preference, severity),
            Matches = new ReviewedFilePath(relativePath).IsSameAs
        };

        return new FileRule
        {
            Id = option.Id,
            Title = TitleOf(option.Choice),
            File = severity.File,
            Language = "C#",
            Main = place,
            Exceptions = Array.Empty<FileRulePlace>(),
            Preference = preference,
            SeveritySource = severity
        };
    }

    private FileRuleOrigin OriginOf(StyleSetting setting)
    {
        return new FileRuleOrigin
        {
            File = RelativePath(setting.File),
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

    private string RelativePath(string path)
    {
        return Path.GetRelativePath(_repositoryRoot, path).Replace('\\', '/');
    }
}