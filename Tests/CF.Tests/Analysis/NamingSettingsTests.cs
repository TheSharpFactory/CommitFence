using System;
using System.Collections.Generic;
using System.Text;
using CF.Analysis.Style;
using CF.Core.Rules;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Which rules are used and at which severity is what the SDK's own naming check does with the same lines. Where a rule is
/// not described in full, the SDK sometimes uses it for more than it says, and then it is left out here.
/// </summary>
public sealed class NamingSettingsTests
{
    private static string RootPath { get; } = "/repo/.editorconfig";
    private static string ChildPath { get; } = "/repo/child/.editorconfig";
    private static string Category { get; } = "dotnet_analyzer_diagnostic.category-Style.severity";
    private static string ById { get; } = "dotnet_diagnostic.IDE1006.severity";

    private EditorConfigStyle _refused;

    private static EditorConfigStyle Style(params string[] texts)
    {
        var configs = new ProjectFileText[texts.Length];
        var paths = new string[] { RootPath, ChildPath };

        for(var i = 0; i < texts.Length; i++)
        {
            configs[i] = new ProjectFileText(paths[i], texts[i]);
        }

        return new EditorConfigStyle(configs);
    }

    /// <summary>
    /// The seven lines of a rule for methods, with a group and a style of the same name.
    /// </summary>
    private static string Rule(string name, string severity, string access, string prefix)
    {
        return "dotnet_naming_rule." + name + ".severity = " + severity + "\n"
            + "dotnet_naming_rule." + name + ".symbols = " + name + "\n"
            + "dotnet_naming_rule." + name + ".style = " + name + "\n"
            + "dotnet_naming_symbols." + name + ".applicable_kinds = method\n"
            + "dotnet_naming_symbols." + name + ".applicable_accessibilities = " + access + "\n"
            + "dotnet_naming_style." + name + ".required_prefix = " + prefix + "\n"
            + "dotnet_naming_style." + name + ".capitalization = pascal_case\n";
    }

    /// <summary>
    /// A text with another value for one key, or without its line when the value is null.
    /// </summary>
    private static string WithValue(string text, string key, string value)
    {
        var changed = new StringBuilder();

        foreach(var line in text.AsSpan().EnumerateLines())
        {
            if(!line.StartsWith(key, StringComparison.Ordinal))
                changed.Append(line).Append('\n');
        }

        if(value != null)
            changed.Append(key).Append(" = ").Append(value).Append('\n');

        return changed.ToString();
    }

    private static string Origin(StyleSetting setting)
    {
        return setting.File + ":" + setting.Line + " [" + setting.Section + "] " + setting.Key + "=" + setting.Value;
    }

    /// <summary>
    /// The rule used for a method.
    /// </summary>
    private static NamingRule Used(IReadOnlyList<NamingRule> rules, string access)
    {
        return NamingRule.Select(rules, NamingGroup.Kind("method"), NamingGroup.Access(access), 0);
    }

    /// <summary>
    /// The severity of a rule and the line it comes from, "off" for one that is turned off, or "none" without a rule.
    /// </summary>
    private static string Told(NamingRule rule)
    {
        if(rule == null)
            return "none";

        return rule.Option == null ? "off" : rule.Option.Severity + " " + rule.Option.SeveritySource.Line;
    }

    /// <summary>
    /// Keys and references are matched ignoring case, and a report can still show them as the file writes them.
    /// </summary>
    [Fact]
    public void ARuleIsNamedAsTheFileSpellsItWithTheLinesThatDecideIt()
    {
        var style = Style("root = true\n[*.cs]\n  Dotnet_Naming_Rule.Public_Methods.Style : BIG # a note\ndotnet_naming_rule.PUBLIC_methods.severity = warning\n"
            + "dotnet_naming_rule.public_methods.SYMBOLS = theMethods\ndotnet_naming_symbols.THEMETHODS.applicable_kinds = method\n"
            + "dotnet_naming_style.big.capitalization = pascal_case\ndotnet_naming_style.Big.required_prefix = Do\n");

        var rule = Assert.Single(style.ForFile("/repo/A.cs").Naming);

        Assert.Equal("Public_Methods", rule.Name);
        Assert.Equal("Pascal case, prefix 'Do'", rule.Convention.Description);
        Assert.Same(rule, Used(new NamingRule[] { rule }, "private"));
        Assert.Equal("IDE1006", rule.Option.Id);
        Assert.Equal(StylePreference.Naming, rule.Option.Choice);
        Assert.Equal(RootPath + ":3 [*.cs] Dotnet_Naming_Rule.Public_Methods.Style=BIG", Origin(rule.Option.Preference));
        Assert.Equal(RootPath + ":4 [*.cs] dotnet_naming_rule.PUBLIC_methods.severity=warning", Origin(rule.Option.SeveritySource));
    }

    /// <summary>
    /// "none" turns a rule off for good. Any other word gives way to the ID's own line, the Style line and the line for all
    /// analyzers, in that order, and hides the rule when there is none of them and it is no severity that shows.
    /// </summary>
    /// <param name="own">The severity of the rule.</param>
    /// <param name="lines">Further lines, from line 16 on.</param>
    /// <param name="expected">The severity of the rule for public methods and its line.</param>
    [Theory]
    [InlineData("suggestion", "", "suggestion 2")]
    [InlineData("none", "dotnet_diagnostic.IDE1006.severity = error", "off")]
    [InlineData("NONE", "dotnet_diagnostic.IDE1006.severity = Error", "error 16")]
    [InlineData("silent", "dotnet_analyzer_diagnostic.category-Style.severity = error", "error 16")]
    [InlineData("error", "dotnet_diagnostic.IDE1006.severity = suggestion\ndotnet_analyzer_diagnostic.category-Style.severity = error", "suggestion 16")]
    [InlineData("error", "dotnet_analyzer_diagnostic.severity = error\ndotnet_analyzer_diagnostic.category-Style.severity = warning", "warning 17")]
    [InlineData("loud", "dotnet_analyzer_diagnostic.severity = warning", "warning 16")]
    [InlineData("warning", "dotnet_diagnostic.IDE1006.severity = default\ndotnet_analyzer_diagnostic.severity = error", "warning 2")]
    [InlineData("silent", "", "off")]
    [InlineData("refactoring", "", "off")]
    [InlineData("default", "", "off")]
    [InlineData("unset", "", "off")]
    [InlineData("loud", "", "off")]
    [InlineData("ERROR", "", "off")]
    public void TheSeverityOfARuleGivesWayToTheOneForAll(string own, string lines, string expected)
    {
        var style = Style("[*.cs]\n" + Rule("narrow", own, "public", "x_") + Rule("broad", "error", "*", "y_") + lines + "\n");

        var rules = style.ForFile("/repo/A.cs").Naming;

        // a rule that is off still keeps the broader one from its methods
        Assert.Equal(2, rules.Count);
        Assert.Equal("narrow", Used(rules, "public").Name);
        Assert.Equal(expected, Told(Used(rules, "public")));
        Assert.Equal("broad", Used(rules, "private").Name);
    }

    /// <summary>
    /// A rule without all its parts is left out, and never covers more than it says.
    /// </summary>
    /// <param name="key">The key to change.</param>
    /// <param name="value">Its new value, or null to leave the line out.</param>
    /// <param name="expected">What is used for a public method.</param>
    [Theory]
    [InlineData("dotnet_naming_rule.r.severity", null, "none")]
    [InlineData("dotnet_naming_rule.r.symbols", null, "none")]
    [InlineData("dotnet_naming_rule.r.symbols", "nowhere", "none")]
    [InlineData("dotnet_naming_rule.r.symbols", "unset", "none")]
    [InlineData("dotnet_naming_rule.r.style", null, "none")]
    [InlineData("dotnet_naming_rule.r.style", "unset", "none")]
    [InlineData("dotnet_naming_style.r.capitalization", null, "none")]
    [InlineData("dotnet_naming_style.r.capitalization", "kebab", "none")]
    [InlineData("dotnet_naming_symbols.r.applicable_kinds", "unset", "none")]
    [InlineData("dotnet_naming_symbols.r.applicable_kinds", null, "warning 2")]
    [InlineData("dotnet_naming_symbols.r.applicable_accessibilities", null, "warning 2")]
    public void OnlyACompleteRuleIsUsed(string key, string value, string expected)
    {
        var text = WithValue("[*.cs]\n" + Rule("r", "warning", "public", "x_"), key, value);

        var rules = Style(text).ForFile("/repo/A.cs").Naming;

        Assert.Equal(expected, Told(Used(rules, "public")));
    }

    /// <summary>
    /// A nearer file or a later section changes one line of a rule and leaves the others. "unset" is a prefix like any other.
    /// </summary>
    [Fact]
    public void ANearerLineChangesOnlyItsOwnPart()
    {
        var style = Style("root = true\n[*.cs]\n" + Rule("r", "warning", "*", "x_") + "[Loud.cs]\ndotnet_naming_rule.R.severity = error\n",
            "[*.cs]\ndotnet_naming_style.r.required_prefix = unset\n[Plain.cs]\ndotnet_naming_style.r.required_prefix =\n");

        var loud = Assert.Single(style.ForFile("/repo/Loud.cs").Naming);
        var child = Assert.Single(style.ForFile("/repo/child/A.cs").Naming);
        var plain = Assert.Single(style.ForFile("/repo/child/Plain.cs").Naming);

        Assert.Equal("error 11", Told(loud));
        Assert.Equal("Loud.cs", loud.Option.SeveritySource.Section);
        Assert.Equal("Pascal case, prefix 'x_'", loud.Convention.Description);
        Assert.Equal("warning 3", Told(child));
        Assert.Equal("Pascal case, prefix 'unset'", child.Convention.Description);
        Assert.Equal("Pascal case", plain.Convention.Description);
    }

    /// <summary>
    /// The smaller number goes first, and a text that is no number counts as none.
    /// </summary>
    /// <param name="priority">The priority of the broader rule.</param>
    /// <param name="expected">The rule used for a public method.</param>
    [Theory]
    [InlineData("-1", "broad")]
    [InlineData("1", "narrow")]
    [InlineData("high", "narrow")]
    public void APriorityGoesAheadOfTheNarrowerGroup(string priority, string expected)
    {
        var style = Style("[*.cs]\n" + Rule("narrow", "error", "public", "x_") + Rule("broad", "error", "*", "y_")
            + "dotnet_naming_rule.broad.priority = " + priority + "\n");

        Assert.Equal(expected, Used(style.ForFile("/repo/A.cs").Naming, "public").Name);
    }

    /// <summary>
    /// Files that the same lines apply to share one list. A file with another line, another number of lines or another
    /// severity for all gets its own, and so does the next file that is back at the first lines.
    /// </summary>
    [Fact]
    public void TheLastRulesAreUsedAgainOnlyForTheSameLines()
    {
        var style = Style("root = true\n[*.cs]\n" + Rule("r", "warning", "*", "x_")
            + "[Line.cs]\ndotnet_naming_style.r.required_prefix = x_\n[More.cs]\ndotnet_naming_style.r.required_suffix = Now\n"
            + "[Severity.cs]\n" + ById + " = error\n", "[Other.cs]\nindent_size = 2\n");

        var first = style.ForFile("/repo/A.cs").Naming;

        Assert.Same(first, style.ForFile("/repo/child/Other.cs").Naming);
        Assert.Empty(style.ForFile("/repo/a.txt").Naming);
        Assert.Same(first, style.ForFile("/repo/B.cs").Naming);

        var line = style.ForFile("/repo/Line.cs").Naming;
        var more = style.ForFile("/repo/More.cs").Naming;
        var back = style.ForFile("/repo/A.cs").Naming;
        var severity = style.ForFile("/repo/Severity.cs").Naming;
        var again = style.ForFile("/repo/A.cs").Naming;

        Assert.NotSame(first, line);
        Assert.Equal("Pascal case, prefix 'x_', suffix 'Now'", more[0].Convention.Description);
        Assert.NotSame(first, back);
        Assert.Equal("Pascal case, prefix 'x_'", back[0].Convention.Description);
        Assert.Equal("error 15", Told(severity[0]));
        Assert.Equal("warning 3", Told(again[0]));
    }

    /// <summary>
    /// Rules that report turn the checks of a file on. Without one there is nothing to check.
    /// </summary>
    [Fact]
    public void AFileIsOffWhenNoRuleReports()
    {
        var style = Style("[*.cs]\n" + Rule("r", "warning", "*", "x_") + "[Quiet.cs]\ndotnet_naming_rule.r.severity = none\n"
            + "[Off.cs]\n" + ById + " = none\n[Made.cs]\ngenerated_code = true\n");

        Assert.False(style.ForFile("/repo/A.cs").AreAllOff);
        Assert.True(style.ForFile("/repo/Quiet.cs").AreAllOff);
        Assert.True(style.ForFile("/repo/Off.cs").AreAllOff);
        Assert.True(style.ForFile("/repo/Made.cs").AreAllOff);
        Assert.True(Style("[*.cs]\n" + Category + " = error\n").ForFile("/repo/A.cs").AreAllOff);
    }

    /// <summary>
    /// A misspelled severity for all the rules is told where there are rules, and does not matter where there are none.
    /// </summary>
    [Fact]
    public void AMisspelledSeverityMattersOnlyWithNamingLines()
    {
        _refused = Style("[*.cs]\n" + ById + " = eror\n[A.cs]\n" + Rule("r", "warning", "*", "x_"));

        var exception = Assert.Throws<AnalysisNotReadyException>(ResolveRefused);

        Assert.Equal(RootPath + ", line 2: the value of " + ById + " cannot be read.", exception.Message);
        Assert.Empty(_refused.ForFile("/repo/B.cs").Naming);
    }

    private object ResolveRefused()
    {
        return _refused.ForFile("/repo/A.cs");
    }
}