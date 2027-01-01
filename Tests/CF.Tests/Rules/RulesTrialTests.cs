using System;
using System.Collections.Generic;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Core.Texts;
using CF.Tests.Review.Support;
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

    private static string DirectRule { get; } = /*lang=json,strict*/ "{\"id\":\"DIRECT\",\"language\":\"csharp\",\"for\":\"if-statement\",\"severity\":\"block\",\"title\":\"No braced if directly in src\",\"paths\":[\"src/*.cs\"],\"require\":{\"braces\":false}}";

    private static string RecursiveRule { get; } = /*lang=json,strict*/ "{\"id\":\"RECURSIVE\",\"language\":\"csharp\",\"for\":\"if-statement\",\"severity\":\"block\",\"title\":\"No braced if anywhere below src\",\"paths\":[\"src/**/*.cs\"],\"require\":{\"braces\":false}}";

    private static readonly RuleTrialCase[] _trialCases = new RuleTrialCase[]
    {
        new RuleTrialCase { Name = "a member from standard input, with all three outcomes", FromFile = false, Code = Member, Expected = "stdin(3,5): breaks it|stdin(5,5): follows it|stdin(8,5): not covered|1 breaks it, 1 follows it, 1 not covered." },
        new RuleTrialCase { Name = "indented statements from a file, at their own column", FromFile = true, Code = Statements, Expected = "Snippet.cs(1,9): breaks it|1 breaks it, 0 follows it, 0 not covered." }
    };

    private static readonly UnavailableTrialCase[] _unavailableCases = new UnavailableTrialCase[]
    {
        new UnavailableTrialCase { Name = "an unclosed method", RuleId = "TEAM010", Code = "void A() { if(x) { } ", Expected = "does not parse|(1," },
        new UnavailableTrialCase { Name = "a rule that needs a build", RuleId = "CR25-4", Code = "void A() { }", Expected = "cannot be tried on sample code|compiler's warnings" }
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
        return NamedCases.Names(_trialCases);
    }

    /// <summary>
    /// Unavailable rule trial case names.
    /// </summary>
    /// <returns>The test case names.</returns>
    public static TheoryData<string> Unavailable()
    {
        return NamedCases.Names(_unavailableCases);
    }

    /// <summary>
    /// Invalid settings JSON case names.
    /// </summary>
    /// <returns>The test case names.</returns>
    public static TheoryData<string> Unreadable()
    {
        return NamedCases.Names(_unreadableCases);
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
            var lines = TextPieces.LinesOf(result.Output);
            var isOverride = SingleLineStartingWith(lines, "isOverride");

            Assert.Contains("true or false", isOverride, StringComparison.Ordinal);
            Assert.Contains("reads the file", isOverride, StringComparison.Ordinal);
            var declaredAccess = SingleLineStartingWith(lines, "declaredAccess");

            Assert.Contains("text", declaredAccess, StringComparison.Ordinal);
            Assert.Contains("not known from the file alone", declaredAccess, StringComparison.Ordinal);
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
        var testCase = NamedCases.Find(_trialCases, caseName);

        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule))
        {
            var before = fixture.SettingsBytes();

            fixture.Write("Snippet.cs", testCase.Code);

            var result = testCase.FromFile ? fixture.Commands.Run("rules", "try", "TEAM010", "Snippet.cs") : fixture.Commands.RunWithInput(testCase.Code, "rules", "try", "TEAM010");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            foreach(var part in TextPieces.PiecesOf(testCase.Expected, '|'))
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
        var testCase = NamedCases.Find(_unavailableCases, caseName);

        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule, RulesFixture.WarningRule))
        {
            var result = fixture.Commands.RunWithInput(testCase.Code, "rules", "try", testCase.RuleId);

            Assert.Equal(ExitCode.Incomplete, result.ExitCode);
            foreach(var part in TextPieces.PiecesOf(testCase.Expected, '|'))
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
        var testCase = NamedCases.Find(_unreadableCases, caseName);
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
    /// Trying a rule on a file judges the code only when the rule's paths take the file in: <c>src/*.cs</c> stops at the
    /// folder itself and <c>src/**/*.cs</c> reaches every folder below it. The same code breaks the rule in every file.
    /// </summary>
    /// <param name="file">The file the rules are tried on.</param>
    /// <param name="direct">What the rule for <c>src/*.cs</c> says of the code.</param>
    /// <param name="recursive">What the rule for <c>src/**/*.cs</c> says of the code.</param>
    [Theory]
    [InlineData("src/A.cs", "breaks it", "breaks it")]
    [InlineData("src/deep/down/B.cs", "not covered", "breaks it")]
    [InlineData("other/C.cs", "not covered", "not covered")]
    [InlineData("srcOther/D.cs", "not covered", "not covered")]
    public void TrialJudgesOnlyTheFilesInThePathsOfTheRule(string file, string direct, string recursive)
    {
        using(var fixture = RulesFixture.Canonical(DirectRule, RecursiveRule))
        {
            fixture.Write(file, Visible);

            var directTrial = fixture.Commands.Run("rules", "try", "DIRECT", file);
            var recursiveTrial = fixture.Commands.Run("rules", "try", "RECURSIVE", file);

            Assert.Equal(ExitCode.Passed, directTrial.ExitCode);
            Assert.Equal(ExitCode.Passed, recursiveTrial.ExitCode);
            Assert.StartsWith($"{file}(7,9): {direct}: ", directTrial.Output, StringComparison.Ordinal);
            Assert.StartsWith($"{file}(7,9): {recursive}: ", recursiveTrial.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A file with a conditional section marks the review incomplete, whichever branch is read, unless a blocking finding
    /// occurs elsewhere: a plain scan for the section cannot tell a branch that was read from one that was not.
    /// </summary>
    [Fact]
    public void UnreadConditionalCodeChangesCoverageAndVerdict()
    {
        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule))
        {
            fixture.Write("src/Taken.cs", Taken);
            fixture.Write("src/Hidden.cs", Hidden);
            fixture.Write("src/Visible.cs", Visible);

            // a conditional section is said to be read in part even when the branch that is read is the one the code is for
            var taken = fixture.Commands.Run("review", "--files", "src/Taken.cs");

            Assert.Equal(ExitCode.Incomplete, taken.ExitCode);
            Assert.Contains("src/Taken.cs: incomplete: read in part", taken.Output, StringComparison.Ordinal);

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
}