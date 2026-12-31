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
/// file's .editorconfig chain sets it. Nothing is read from disk and nothing is kept of a file, so files can be checked at
/// the same time.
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
    /// <param name="model">The model the file's analysis already has.</param>
    /// <param name="review">What is asked of the file; it is told whether evidence was missing for a body, a variable or a name.</param>
    /// <returns>The findings of all the checks, in the order of the file.</returns>
    public IReadOnlyList<Finding> ForFile(SemanticModel model, StyleFileReview review)
    {
        var tree = model.SyntaxTree;
        var options = review.Options;
        var findings = new List<Finding>();

        review.MissingBinding = false;
        review.MissingVariableBinding = false;
        review.MissingNamingBinding = false;

        if(options.MultipleBlankLines != null)
            Report(options.MultipleBlankLines, BlankLineMatches(tree), review.Path, findings);

        if(options.NamespaceDeclaration != null)
            Report(options.NamespaceDeclaration, NamespaceDeclarations.Find(tree, options.NamespaceDeclaration, review.Project), review.Path, findings);

        if(options.UsingPlacement != null)
            Report(options.UsingPlacement, UsingPlacement.Find(tree, options.UsingPlacement), review.Path, findings);

        if(options.ModifierOrder != null)
            Report(options.ModifierOrder, ModifierOrdering.Find(tree, options.ModifierOrder), review.Path, findings);

        if(!options.Bodies.AreAllOff)
        {
            var bodies = BodyChecks.Find(model, options.Bodies, review.Project);

            foreach(var option in bodies.MatchedOptions)
            {
                Report(option, bodies.MatchesOf(option), review.Path, findings);
            }

            review.MissingBinding = bodies.MissingBinding;
        }

        if(!options.Variables.AreAllOff)
        {
            var variables = VariableTypeChecks.Find(model, options.Variables);

            Report(options.Variables.BuiltIn, variables.MatchesOf(options.Variables.BuiltIn), review.Path, findings);
            Report(options.Variables.Apparent, variables.MatchesOf(options.Variables.Apparent), review.Path, findings);
            Report(options.Variables.Elsewhere, variables.MatchesOf(options.Variables.Elsewhere), review.Path, findings);

            review.MissingVariableBinding = variables.MissingBinding;
        }

        if(options.Naming.Count > 0)
        {
            var naming = NamingChecks.Find(model, options.Naming);

            ReportNames(naming.Matches, review.Path, findings);

            review.MissingNamingBinding = naming.MissingBinding;
        }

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

    // a check that is off comes as null, with no matches
    private void Report(StyleOption option, IReadOnlyList<StyleMatch> matches, string absoluteSourcePath, List<Finding> findings)
    {
        if(matches.Count == 0)
            return;

        var rule = RuleOf(option, RelativePath(absoluteSourcePath));
        var message = MessageOf(option);

        foreach(var match in matches)
        {
            findings.Add(FindingOf(rule, match, message, absoluteSourcePath));
        }
    }

    // the naming rules share one ID, and each has lines and a severity of its own
    private void ReportNames(IReadOnlyList<NamingMatch> matches, string absoluteSourcePath, List<Finding> findings)
    {
        if(matches.Count == 0)
            return;

        var resolved = new Dictionary<NamingRule, FileRule>();

        foreach(var match in matches)
        {
            if(!resolved.TryGetValue(match.Rule, out var rule))
            {
                rule = RuleOf(match.Rule.Option, RelativePath(absoluteSourcePath));
                resolved.Add(match.Rule, rule);
            }

            findings.Add(FindingOf(rule, new StyleMatch(match.Span, match.Span), MessageOf(match), absoluteSourcePath));
        }
    }

    private static Finding FindingOf(FileRule rule, StyleMatch match, string message, string absoluteSourcePath)
    {
        return new Finding
        {
            RuleId = rule.Id,
            Source = FindingSource.EditorConfig,
            Severity = Strictness.Standard.EffectOf(rule.Setting).Value,
            FileSeverity = rule.Setting,
            Language = "csharp",
            File = absoluteSourcePath,
            Line = match.Location.StartLine,
            Column = match.Location.StartColumn,
            Message = message,
            Reach = ArtifactReach.OfSpan(match.Reach),
            ResolvedFileRule = rule
        };
    }

    private static string TitleOf(StyleOption option)
    {
        switch(option.Choice)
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
            case StylePreference.BlockBody:
            case StylePreference.ExpressionBody:
            case StylePreference.SingleLineExpressionBody:
                return BodyMessages.TitleOf(option);
            case StylePreference.ImplicitType:
                return "Use var instead of an explicit type";
            case StylePreference.ExplicitType:
                return "Use an explicit type instead of var";
            case StylePreference.Naming:
                return "Naming rule violation";
            default:
                throw new ArgumentOutOfRangeException(nameof(option), option.Choice, null);
        }
    }

    private static string MessageOf(NamingMatch match)
    {
        return "The name '" + match.Name + "' does not follow the naming rule '" + match.Rule.Name + "': " + match.Rule.Convention.Description + ".";
    }

    private static string MessageOf(StyleOption option)
    {
        switch(option.Choice)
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
            case StylePreference.BlockBody:
            case StylePreference.ExpressionBody:
            case StylePreference.SingleLineExpressionBody:
                return BodyMessages.MessageOf(option);
            case StylePreference.ImplicitType:
                return "Use var instead of an explicit type.";
            case StylePreference.ExplicitType:
                return "Use an explicit type instead of var.";
            default:
                throw new ArgumentOutOfRangeException(nameof(option), option.Choice, null);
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
            Title = TitleOf(option),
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