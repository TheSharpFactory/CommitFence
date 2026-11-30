using System;
using CF.Core.Review;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// What trying a team rule on sample code answers, through the command line: the answers a person sees for pasted code and
/// for a file.
/// </summary>
public sealed class SampleCodeTrialTests
{
    private static string AtMostFourParameters { get; } = /*lang=json,strict*/ "{\"id\":\"CR20-1\",\"language\":\"csharp\",\"for\":\"method\",\"severity\":\"block\",\"title\":\"Rule 20: at most four parameters\",\"require\":{\"parameterCount\":{\"atMost\":4}}}";

    private static string NoLambdas { get; } = /*lang=json,strict*/ "{\"id\":\"CR15-3\",\"language\":\"csharp\",\"for\":\"construct\",\"severity\":\"block\",\"title\":\"Rule 15: no lambdas, anonymous methods, local functions or query syntax\",\"where\":{\"kind\":[\"lambda\",\"anonymous-method\",\"local-function\",\"query-expression\"]},\"forbid\":true}";

    private static string BlankLineBeforeAssertions { get; } = /*lang=json,strict*/ "{\"id\":\"CR08-4\",\"language\":\"csharp\",\"for\":\"statement\",\"severity\":\"block\",\"title\":\"Rule 8: in tests, a blank line before the assertions\",\"where\":{\"firstAssert\":true},\"require\":{\"blankLineBefore\":true}}";

    private static string SolutionsAreSlnx { get; } = /*lang=json,strict*/ "{\"id\":\"CR37-3\",\"language\":\"csharp\",\"for\":\"solution\",\"severity\":\"block\",\"title\":\"Rule 37: solutions are .slnx, never .sln\",\"require\":{\"format\":\"slnx\"}}";

    private static string ProjectsTargetNet11 { get; } = /*lang=json,strict*/ "{\"id\":\"CR37-1\",\"language\":\"csharp\",\"for\":\"project\",\"severity\":\"block\",\"title\":\"Projects target net11.0\",\"require\":{\"targetFramework\":\"net11.0\"}}";

    private static string Member { get; } = "public void Send(int a, int b, int c, int d, int e) { }";

    private static string Construct { get; } = """
        public string FormatCustomer(Invoice invoice)
        {
            var name = invoice?.Customer ?? "Cash";
            List<string> tags = new();
            return tags.FirstOrDefault(tag => tag.Length > 0) ?? name;
        }
        """;

    private static string TestMethod { get; } = """
        [Fact]
        public void Adds()
        {
            var total = 1 + 1;
            Assert.Equal(2, total);
        }
        """;

    /// <summary>One member pasted on its own is one method: the rule on parameters breaks it once.</summary>
    [Fact]
    public void AMemberPastedOnItsOwnIsOneMethodThatBreaksTheParameterRule()
    {
        using(var fixture = RulesFixture.Canonical(AtMostFourParameters))
        {
            var result = fixture.Commands.RunWithInput(Member, "rules", "try", "CR20-1");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Contains("stdin(1,1): breaks it: parameterCount is 5", result.Output, StringComparison.Ordinal);
            Assert.Contains("1 breaks it, 0 follows it, 0 not covered.", result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>The example of the constructs breaks the rule on lambdas once, at the lambda.</summary>
    [Fact]
    public void TheConstructExampleBreaksTheRuleOnLambdasOnce()
    {
        using(var fixture = RulesFixture.Canonical(NoLambdas))
        {
            var result = fixture.Commands.RunWithInput(Construct, "rules", "try", "CR15-3");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Contains("stdin(5,32): breaks it: the rule forbids this construct", result.Output, StringComparison.Ordinal);
            Assert.Contains("1 breaks it, 0 follows it, 4 not covered.", result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>A test method pasted on its own breaks the rule on a blank line before the assertions.</summary>
    [Fact]
    public void ATestMethodWithNoBlankLineBeforeItsAssertionBreaksTheRule()
    {
        using(var fixture = RulesFixture.Canonical(BlankLineBeforeAssertions))
        {
            var result = fixture.Commands.RunWithInput(TestMethod, "rules", "try", "CR08-4");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Contains("stdin(5,5): breaks it: blankLineBefore is false", result.Output, StringComparison.Ordinal);
            Assert.Contains("1 breaks it, 0 follows it, 1 not covered.", result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>A rule on solutions is tried on a .sln, which breaks it, and on a .slnx, which follows it.</summary>
    [Fact]
    public void ARuleOnSolutionsIsTriedOnASolutionFile()
    {
        using(var fixture = RulesFixture.Canonical(SolutionsAreSlnx))
        {
            fixture.Write("Legacy.sln", "Microsoft Visual Studio Solution File, Format Version 12.00\n");
            fixture.Write("Modern.slnx", "<Solution>\n  <Project Path=\"App/App.csproj\" />\n</Solution>\n");

            var legacy = fixture.Commands.Run("rules", "try", "CR37-3", "Legacy.sln");
            var modern = fixture.Commands.Run("rules", "try", "CR37-3", "Modern.slnx");

            Assert.Equal(ExitCode.Passed, legacy.ExitCode);
            Assert.Contains("Legacy.sln(1,1): breaks it: format is sln, the rule requires slnx", legacy.Output, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Passed, modern.ExitCode);
            Assert.Contains("Modern.slnx(1,1): follows it", modern.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>A rule that asks what only an evaluated project knows cannot be tried on a project file.</summary>
    [Fact]
    public void ARuleOnWhatOnlyAnEvaluatedProjectKnowsCannotBeTriedOnAProjectFile()
    {
        using(var fixture = RulesFixture.Canonical(ProjectsTargetNet11))
        {
            fixture.Write("App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net9.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");

            var result = fixture.Commands.Run("rules", "try", "CR37-1", "App.csproj");

            Assert.Equal(ExitCode.Incomplete, result.ExitCode);
            Assert.Contains("CR37-1: cannot be tried", result.Output, StringComparison.Ordinal);
        }
    }
}