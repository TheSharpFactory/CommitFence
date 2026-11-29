using System;
using System.Collections.Generic;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Core.Structure;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// What the catalog, the trial of a rule, the reading of the settings file and the patterns of a rule say.
/// </summary>
public sealed class RulesTrialTests
{
    private static string Member { get; } = """
        public void Send(Invoice invoice)
        {
            if(invoice.Paid) { return; }

            if(invoice.Late)
                return;

            if(invoice.Count > 0)
            {
                invoice.Count = 0;
                return;
            }
        }

        """;

    private static string Statements { get; } = "        if(a) { return; }\n        return;\n";

    private static string Taken { get; } = "namespace Sample;\n\npublic class Taken\n{\n    public int Run(int v)\n    {\n#if !FEATURE\n        return v;\n#endif\n    }\n}\n";

    private static string Hidden { get; } = "namespace Sample;\n\npublic class Hidden\n{\n    public int Run(int v)\n    {\n#if FEATURE\n        if(v > 0) { return 1; }\n#endif\n        return 0;\n    }\n}\n";

    private static string Visible { get; } = "namespace Sample;\n\npublic class Visible\n{\n    public int Run(int v)\n    {\n        if(v > 0) { return 1; }\n\n        return 0;\n    }\n}\n";

    private static readonly string[] _patternFiles = new string[] { "src/A.cs", "src/deep/B.cs", "other/C.cs", "srcOther/D.cs" };
    private static readonly string[] _recursivePattern = new string[] { "src/**/*.cs" };
    private static readonly string[] _directPattern = new string[] { "src/*.cs" };
    private static readonly string[] _expectedRecursiveFiles = new string[] { "src/A.cs", "src/deep/B.cs" };
    private static readonly string[] _expectedDirectFiles = new string[] { "src/A.cs" };

    private static readonly RuleTrialCase[] _trialCases = new RuleTrialCase[]
    {
        new RuleTrialCase { Name = "a member from standard input, with all three outcomes", FromFile = false, Code = Member, Expected = "stdin(3,5): breaks it|stdin(5,5): follows it|stdin(8,5): not covered|1 breaks it, 1 follows it, 1 not covered." },
        new RuleTrialCase { Name = "indented statements from a file, at their own column", FromFile = true, Code = Statements, Expected = "Snippet.cs(1,9): breaks it|1 breaks it, 0 follows it, 0 not covered." }
    };

    private static readonly UnavailableTrialCase[] _unavailableCases = new UnavailableTrialCase[]
    {
        new UnavailableTrialCase { Name = "an unclosed method", RuleId = "TEAM010", Code = "void A() { if(x) { } ", Expected = "does not parse|(1," },
        new UnavailableTrialCase { Name = "a rule that needs a build", RuleId = "TEAM012", Code = "void A() { }", Expected = "cannot be tried without a build" }
    };

    private static readonly UnreadableSettingsCase[] _unreadableCases = new UnreadableSettingsCase[]
    {
        new UnreadableSettingsCase { Name = "malformed JSON", Text = "{ \"rules\": [ { \"id\": \"A\"\n \"language\": \"csharp\" } ] }", Marker = "\"language\"", ExpectedMessage = "not valid JSON" },
        new UnreadableSettingsCase { Name = "an unknown member of a rule", Text = /*lang=json,strict*/ "{\n    \"rules\": [\n        {\n            \"id\": \"A\",\n            \"colour\": \"red\"\n        }\n    ]\n}\n", Marker = "\"colour\"", ExpectedMessage = "'colour' is not known in a rule" },
        new UnreadableSettingsCase { Name = "a null in a list", Text = /*lang=json,strict*/ "{\n    \"rules\": [\n        {\n            \"id\": \"A\",\n            \"paths\": [ null ]\n        }\n    ]\n}\n", Marker = "null", ExpectedMessage = "is null" }
    };

    /// <summary>
    /// Rule trial case names testing input from stdin and from files.
    /// </summary>
    /// <returns>The test case names.</returns>
    public static TheoryData<string> Trials()
    {
        var names = new TheoryData<string>();

        foreach(var item in _trialCases)
        {
            names.Add(item.Name);
        }

        return names;
    }

    /// <summary>
    /// Unavailable rule trial case names.
    /// </summary>
    /// <returns>The test case names.</returns>
    public static TheoryData<string> Unavailable()
    {
        var names = new TheoryData<string>();

        foreach(var item in _unavailableCases)
        {
            names.Add(item.Name);
        }

        return names;
    }

    /// <summary>
    /// Invalid settings JSON case names.
    /// </summary>
    /// <returns>The test case names.</returns>
    public static TheoryData<string> Unreadable()
    {
        var names = new TheoryData<string>();

        foreach(var item in _unreadableCases)
        {
            names.Add(item.Name);
        }

        return names;
    }

    private static RuleTrialCase FindTrialCase(string caseName)
    {
        foreach(var item in _trialCases)
        {
            if(string.CompareOrdinal(item.Name, caseName) == 0)
                return item;
        }

        throw new InvalidOperationException("Unknown trial case: " + caseName);
    }

    private static UnavailableTrialCase FindUnavailableCase(string caseName)
    {
        foreach(var item in _unavailableCases)
        {
            if(string.CompareOrdinal(item.Name, caseName) == 0)
                return item;
        }

        throw new InvalidOperationException("Unknown unavailable case: " + caseName);
    }

    private static UnreadableSettingsCase FindUnreadableCase(string caseName)
    {
        foreach(var item in _unreadableCases)
        {
            if(string.CompareOrdinal(item.Name, caseName) == 0)
                return item;
        }

        throw new InvalidOperationException("Unknown unreadable case: " + caseName);
    }

    private static void AssertPlace(string text, string marker, SettingsException exception)
    {
        var offset = text.AsSpan().IndexOf(marker.AsSpan(), StringComparison.Ordinal);
        var prefix = text.AsSpan().Slice(0, offset);
        var line = 1;

        foreach(var character in prefix)
        {
            if(character == '\n')
                line++;
        }

        var lastBreak = text.AsSpan().Slice(0, offset + 1).LastIndexOf('\n');
        var column = offset - (lastBreak + 1) + 1;

        Assert.Equal(line, exception.Line);
        Assert.Equal(column, exception.Column);
    }

    /// <summary>
    /// The catalog command describes only the requested artifact type and its properties.
    /// </summary>
    [Fact]
    public void CatalogDescribesTheRequestedArtifact()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ "{ \"rules\": [] }"))
        {
            var result = fixture.Commands.Run("catalog", "csharp", "method");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            var lines = SplitTrimmedLines(result.Output);
            var isOverride = SingleLineStartingWith(lines, "isOverride");

            Assert.Contains("true or false", isOverride, StringComparison.Ordinal);
            Assert.Contains("reads the file", isOverride, StringComparison.Ordinal);
            var declaredAccess = SingleLineStartingWith(lines, "declaredAccess");

            Assert.Contains("text", declaredAccess, StringComparison.Ordinal);
            Assert.Contains("needs the build", declaredAccess, StringComparison.Ordinal);
            Assert.DoesNotContain("if-statement", result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Trying a rule reports each verdict at the original line and column whether read from stdin or a file.
    /// </summary>
    /// <param name="caseName">The name of the rule trial case to run.</param>
    [Theory]
    [MemberData(nameof(Trials))]
    public void TrialReportsVerdictsAtOriginalPositions(string caseName)
    {
        var testCase = FindTrialCase(caseName);

        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule))
        {
            var before = fixture.SettingsBytes();

            fixture.Write("Snippet.cs", testCase.Code);

            var result = testCase.FromFile ? fixture.Commands.Run("rules", "try", "TEAM010", "Snippet.cs") : fixture.Commands.RunWithInput(testCase.Code, "rules", "try", "TEAM010");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            foreach(var part in SplitBy(testCase.Expected, '|'))
            {
                Assert.Contains(part, result.Output, StringComparison.Ordinal);
            }

            if(!testCase.FromFile)
            {
                Assert.Contains("braces is true", result.Output, StringComparison.Ordinal);
                Assert.Contains("statementsInBody is 2", result.Output, StringComparison.Ordinal);
            }

            Assert.Equal(before, fixture.SettingsBytes());
        }
    }

    /// <summary>
    /// Trying a rule on unparseable code or a rule requiring a build returns an incomplete exit code.
    /// </summary>
    /// <param name="caseName">The name of the unavailable trial case to run.</param>
    [Theory]
    [MemberData(nameof(Unavailable))]
    public void UnavailableTrialReturnsIncomplete(string caseName)
    {
        var testCase = FindUnavailableCase(caseName);

        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule, RulesFixture.ClockRule))
        {
            var result = fixture.Commands.RunWithInput(testCase.Code, "rules", "try", testCase.RuleId);

            Assert.Equal(ExitCode.Incomplete, result.ExitCode);
            foreach(var part in SplitBy(testCase.Expected, '|'))
            {
                Assert.Contains(part, result.Output, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// Settings parsing failures report the expected message at the exact line and column of the invalid token.
    /// </summary>
    /// <param name="caseName">The name of the unreadable settings case to run.</param>
    [Theory]
    [MemberData(nameof(Unreadable))]
    public void SettingsReaderLocatesTheInvalidToken(string caseName)
    {
        var testCase = FindUnreadableCase(caseName);
        var exception = (SettingsException)null;

        try
        {
            RulesFixture.Parse(testCase.Text);
        }
        catch(SettingsException thrown)
        {
            exception = thrown;
        }

        Assert.NotNull(exception);
        Assert.Contains(testCase.ExpectedMessage, exception.Message, StringComparison.Ordinal);
        AssertPlace(testCase.Text, testCase.Marker, exception);
    }

    /// <summary>
    /// Rule path filters distinguish recursive <c>**</c> globs from direct folder globs.
    /// </summary>
    [Fact]
    public void RulePatternsSelectTheIntendedFiles()
    {
        var recursive = FilterMatchingFiles(_patternFiles, _recursivePattern);
        var direct = FilterMatchingFiles(_patternFiles, _directPattern);

        Assert.Equal(_expectedRecursiveFiles, recursive);
        Assert.Equal(_expectedDirectFiles, direct);
    }

    /// <summary>
    /// Conditional compilation branches that are skipped mark the review incomplete unless a blocking finding occurs elsewhere.
    /// </summary>
    [Fact]
    public void UnreadConditionalCodeChangesCoverageAndVerdict()
    {
        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule))
        {
            fixture.Write("src/Taken.cs", Taken);
            fixture.Write("src/Hidden.cs", Hidden);
            fixture.Write("src/Visible.cs", Visible);

            // a conditional section whose one branch is the one that is read leaves nothing unread
            var taken = fixture.Commands.Run("review", "--files", "src/Taken.cs");

            Assert.Equal(ExitCode.Passed, taken.ExitCode);
            Assert.DoesNotContain("read in part", taken.Output, StringComparison.Ordinal);

            // a breach behind a symbol is not seen, so a pass would be a pass nobody earned
            var hidden = fixture.Commands.Run("review", "--files", "src/Hidden.cs");

            Assert.Equal(ExitCode.Incomplete, hidden.ExitCode);
            Assert.Contains("src/Hidden.cs: incomplete: read in part", hidden.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("TEAM010", hidden.Output, StringComparison.Ordinal);
            Assert.Contains("0 of 1 files reviewed", hidden.Output, StringComparison.Ordinal);

            // a blocking finding elsewhere decides the verdict, and the partial file is still named
            var both = fixture.Commands.Run("review", "--files", "src/Hidden.cs", "src/Visible.cs");

            Assert.Equal(ExitCode.Blocked, both.ExitCode);
            Assert.Contains("src/Visible.cs(7,9): error TEAM010", both.Output, StringComparison.Ordinal);
            Assert.Contains("src/Hidden.cs: incomplete: read in part", both.Output, StringComparison.Ordinal);
            Assert.Contains("1 of 2 files reviewed", both.Output, StringComparison.Ordinal);
        }
    }

    private static List<string> SplitTrimmedLines(string text)
    {
        var lines = new List<string>();
        var remaining = text.AsSpan();

        while(true)
        {
            var end = remaining.IndexOf('\n');

            if(end < 0)
            {
                lines.Add(remaining.TrimEnd('\r').ToString());
                return lines;
            }

            lines.Add(remaining.Slice(0, end).TrimEnd('\r').ToString());
            remaining = remaining.Slice(end + 1);
        }
    }

    private static string SingleLineStartingWith(IReadOnlyList<string> lines, string prefix)
    {
        var matches = new List<string>();

        foreach(var line in lines)
        {
            if(line.AsSpan().TrimStart().StartsWith(prefix, StringComparison.Ordinal))
                matches.Add(line);
        }

        return Assert.Single(matches);
    }

    private static List<string> SplitBy(string text, char separator)
    {
        var parts = new List<string>();
        var remaining = text.AsSpan();

        while(true)
        {
            var index = remaining.IndexOf(separator);

            if(index < 0)
            {
                parts.Add(remaining.ToString());
                return parts;
            }

            parts.Add(remaining.Slice(0, index).ToString());
            remaining = remaining.Slice(index + 1);
        }
    }

    private static List<string> FilterMatchingFiles(string[] files, string[] patterns)
    {
        var matches = new List<string>();

        foreach(var file in files)
        {
            if(PathFilter.Matches(patterns, file))
                matches.Add(file);
        }

        return matches;
    }
}