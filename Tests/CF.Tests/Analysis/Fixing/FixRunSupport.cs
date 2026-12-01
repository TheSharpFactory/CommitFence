using System;
using System.Collections.Generic;
using CF.Analysis;
using CF.Analysis.Fixing;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Rules;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// Builds the rules and texts the tests of a fix run use. The rules are written for the test, with made-up ids.
/// </summary>
internal static class FixRunSupport
{
    public static string SamplePath { get; } = "/work/Sample.cs";

    /// <summary>The lines joined with a line feed, and one more at the end.</summary>
    public static string Lines(params string[] lines)
    {
        return string.Join("\n", lines) + "\n";
    }

    /// <summary>A class with one method whose body is the lines given, each already indented as it stands in the file.</summary>
    public static string InMethod(params string[] body)
    {
        var lines = new List<string>
        {
            "class A",
            "{",
            "    int M(bool a, bool b, bool c, int x)",
            "    {"
        };

        lines.AddRange(body);
        lines.Add("    }");
        lines.Add("}");

        return Lines(lines.ToArray());
    }

    /// <summary>The same text with carriage return and line feed ending each line.</summary>
    public static string WithCrLf(string text)
    {
        return text.Replace("\n", "\r\n");
    }

    /// <summary>The same text indented with tabs, four spaces being one tab.</summary>
    public static string WithTabs(string text)
    {
        return text.Replace("    ", "\t");
    }

    public static RuleDefinition Requiring(string id, string artifactType, RuleCondition[] where, RuleCondition[] require)
    {
        return new RuleDefinition
        {
            Id = id,
            Language = "csharp",
            ArtifactType = artifactType,
            Severity = Severity.Block,
            Title = "The rule " + id,
            Where = where,
            Require = require,
            Forbid = false,
            Paths = Array.Empty<string>(),
            Enabled = true
        };
    }

    public static RuleDefinition Forbidding(string id, string artifactType, RuleCondition[] where)
    {
        return new RuleDefinition
        {
            Id = id,
            Language = "csharp",
            ArtifactType = artifactType,
            Severity = Severity.Block,
            Title = "The rule " + id,
            Where = where,
            Require = NoConditions,
            Forbid = true,
            Paths = Array.Empty<string>(),
            Enabled = true
        };
    }

    /// <summary>A rule that requires the body of every if statement to be inside braces, or not.</summary>
    public static RuleDefinition IfBraces(string id, bool braces)
    {
        var require = Conditions(Condition("braces", Comparison.Is, Flag(braces)));

        return Requiring(id, "if-statement", NoConditions, require);
    }

    /// <summary>A rule that requires the body of every loop to be inside braces, or not.</summary>
    public static RuleDefinition LoopBraces(string id, bool braces)
    {
        var require = Conditions(Condition("braces", Comparison.Is, Flag(braces)));

        return Requiring(id, "loop", NoConditions, require);
    }

    /// <summary>A rule that requires an empty line above the statements of one kind, or none.</summary>
    public static RuleDefinition BlankLine(string id, string kind, bool wanted)
    {
        var where = Conditions(Condition("kind", Comparison.Is, Text(kind)));
        var require = Conditions(Condition("blankLineBefore", Comparison.Is, Flag(wanted)));

        return Requiring(id, "statement", where, require);
    }

    /// <summary>The file the fix is given: the sample path, only a name, and the text.</summary>
    public static CodeToFix FileOf(string text)
    {
        return new CodeToFix { Path = SamplePath, Text = text };
    }

    /// <summary>Fixes the text for the rule, with the writers of the product.</summary>
    public static FixedCode Fix(string text, RuleDefinition rule)
    {
        return CodeAnalyzer.FixFile(FileOf(text), rule);
    }

    /// <summary>Fixes the text for the rule, with the writers of a catalog made for the test.</summary>
    public static FixedCode Fix(CodeToFix code, RuleDefinition rule, WriterCatalog writers)
    {
        return CodeAnalyzer.FixFile(code, rule, writers);
    }

    /// <summary>A catalog with the writers of the test only.</summary>
    public static WriterCatalog Catalog(params IPropertyWriter[] writers)
    {
        return CatalogOf(writers, PlainForms());
    }
}