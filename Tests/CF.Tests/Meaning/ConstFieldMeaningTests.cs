using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Review;
using CF.Tests.Meaning.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>Whether a const field is needed as a constant, as the build says.</summary>
public sealed class ConstFieldMeaningTests
{
    private static readonly string[] _extraSymbols = { "EXTRA" };

    private static string Constants { get; } = "Constants.cs";
    private static string Users { get; } = "Users.cs";
    private static string ConstantsSource { get; } = """
        namespace Examples;

        internal sealed class MarkerAttribute : System.Attribute
        {
            public MarkerAttribute(string text)
            {
            }
        }

        internal static class Constants
        {
            public const string AttributeName = "a";
            public const int CaseLabel = 1;
            public const int PatternValue = 2;
            public const int ArmValue = 3;
            public const int Jump = 4;
            public const int Optional = 5;
            public const int Member = 6;
            public const int Named = 7;
            public const int Plain = 8;
            public const int First = 9;
            public const int Second = First + 1;
            public const int Third = 11;
            public const int Fourth = Third + 1;
            public const int Pair = 13, Mate = 14;
            public static readonly int Writable = 15;
        }
        """;
    private static string UsersSource { get; } = """
        namespace Examples;

        [Marker(Constants.AttributeName)]
        internal enum Mode
        {
            Zero = Constants.Member
        }

        internal sealed class User
        {
            public string Run(int value, int other = Constants.Optional)
            {
                switch(value)
                {
                    case Constants.CaseLabel:
                        goto case Constants.Jump;
                    case 4:
                        break;
                    case Constants.Fourth:
                        break;
                    case Constants.Mate:
                        break;
                }

                var arm = value switch { Constants.ArmValue => 1, _ => 0 };
                var pattern = value is Constants.PatternValue;
                var text = nameof(Constants.Named);
                return text + (value + Constants.Plain + arm + other + (pattern ? 1 : 0));
            }
        }
        """;
    private static string Fixed { get; } = """
        namespace Examples;

        internal unsafe struct Buffer
        {
            public const int Size = 4;
            public const int Unused = 5;
            public fixed byte Data[Size];
        }
        """;
    private static string LocalConst { get; } = """
        namespace Examples;

        internal sealed class Example
        {
            public const int Limit = 3;

            public int Run()
            {
                const int Local = Limit + 1;
                return Local;
            }
        }
        """;
    private static string SwitchedOff { get; } = """
        namespace Examples;

        internal sealed class Example
        {
            public const int Always = 1;
        #if EXTRA
            public const int Extra = 2;
            public int Value;
        #endif
        }
        """;

    private static readonly Dictionary<string, bool> _expected = new Dictionary<string, bool>(System.StringComparer.Ordinal)
    {
        ["AttributeName"] = true,
        ["CaseLabel"] = true,
        ["PatternValue"] = true,
        ["ArmValue"] = true,
        ["Jump"] = true,
        ["Optional"] = true,
        ["Member"] = true,
        ["Named"] = false,
        ["Plain"] = false,
        ["First"] = false,
        ["Second"] = false,
        ["Third"] = true,
        ["Fourth"] = true,
        ["Pair"] = true,
        ["Writable"] = false
    };

    [Fact]
    public void AConstIsNeededWhereTheLanguageAsksForAConstantEvenFromAnotherFile()
    {
        var sources = new Dictionary<string, string>(System.StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };

        var artifacts = BuildChecksFixture.Read(sources, Constants, new CompileSettings());

        var fields = BuildChecksFixture.OfType(artifacts, "field");

        Assert.Equal(_expected.Count, fields.Count);
        foreach(var field in fields)
        {
            Assert.Equal(_expected[BuildChecksFixture.Text(field, "name")], BuildChecksFixture.Flag(field, "neededAsConstant"));
        }
    }

    [Fact]
    public void ANameInsideNameofIsNotAUse()
    {
        var sources = new Dictionary<string, string>(System.StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };

        var artifacts = BuildChecksFixture.Read(sources, Constants, new CompileSettings());

        var named = BuildChecksFixture.OfType(artifacts, "field").Single(candidate => BuildChecksFixture.Text(candidate, "name") == "Named");

        Assert.False(BuildChecksFixture.Flag(named, "neededAsConstant"));
    }

    [Fact]
    public void AChainOfConstsIsNeededOnlyWhenItsLastLinkIs()
    {
        var sources = new Dictionary<string, string>(System.StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };

        var artifacts = BuildChecksFixture.Read(sources, Constants, new CompileSettings());

        // First and Second: nothing uses Second; Third and Fourth: Fourth is a case label, and its initializer needs Third
        var fields = BuildChecksFixture.OfType(artifacts, "field");

        Assert.False(BuildChecksFixture.Flag(fields.Single(field => BuildChecksFixture.Text(field, "name") == "First"), "neededAsConstant"));
        Assert.False(BuildChecksFixture.Flag(fields.Single(field => BuildChecksFixture.Text(field, "name") == "Second"), "neededAsConstant"));
        Assert.True(BuildChecksFixture.Flag(fields.Single(field => BuildChecksFixture.Text(field, "name") == "Third"), "neededAsConstant"));
        Assert.True(BuildChecksFixture.Flag(fields.Single(field => BuildChecksFixture.Text(field, "name") == "Fourth"), "neededAsConstant"));
    }

    [Fact]
    public void ADeclarationOfSeveralConstsIsNeededWhenAnyOfThemIs()
    {
        var sources = new Dictionary<string, string>(System.StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };

        var artifacts = BuildChecksFixture.Read(sources, Constants, new CompileSettings());

        // Mate is a case label; Pair is declared with it
        var pair = BuildChecksFixture.OfType(artifacts, "field").Single(field => BuildChecksFixture.Text(field, "name") == "Pair");

        Assert.Equal(2, pair.FindProperty("variables").Value.Number);
        Assert.True(BuildChecksFixture.Flag(pair, "neededAsConstant"));
    }

    [Fact]
    public void AFixedSizeBufferNeedsItsSizeAsAConstant()
    {
        var sources = new Dictionary<string, string>(System.StringComparer.Ordinal) { ["Buffer.cs"] = Fixed };

        var artifacts = BuildChecksFixture.Read(sources, "Buffer.cs", new CompileSettings { AllowUnsafe = true });

        var fields = BuildChecksFixture.OfType(artifacts, "field");

        Assert.True(BuildChecksFixture.Flag(fields.Single(field => BuildChecksFixture.Text(field, "name") == "Size"), "neededAsConstant"));
        Assert.False(BuildChecksFixture.Flag(fields.Single(field => BuildChecksFixture.Text(field, "name") == "Unused"), "neededAsConstant"));
        Assert.False(BuildChecksFixture.Flag(fields.Single(field => BuildChecksFixture.Text(field, "name") == "Data"), "neededAsConstant"));
    }

    [Fact]
    public void ALocalConstCannotBeWrittenWithoutAConstant()
    {
        var artifacts = BuildChecksFixture.Read("Example.cs", LocalConst);

        var limit = Assert.Single(BuildChecksFixture.OfType(artifacts, "field"));

        Assert.True(BuildChecksFixture.Flag(limit, "neededAsConstant"));
    }

    [Fact]
    public void AConstThatNoBuildCompiledIsLeftOutAndAFieldThatIsNotConstIsKept()
    {
        var sources = new Dictionary<string, string>(System.StringComparer.Ordinal) { ["Example.cs"] = SwitchedOff };
        var analysis = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-const-off"), sources, new CompileSettings());

        var artifacts = BuildChecksFixture.Read(sources, "Example.cs", new[] { analysis }, _extraSymbols);

        var names = BuildChecksFixture.OfType(artifacts, "field").Select(field => BuildChecksFixture.Text(field, "name")).ToArray();
        var expectedNames = new[] { "Always", "Value" };

        Assert.Equal(expectedNames, names);
        var value = BuildChecksFixture.OfType(artifacts, "field").Single(field => BuildChecksFixture.Text(field, "name") == "Value");

        Assert.False(BuildChecksFixture.Flag(value, "neededAsConstant"));
    }

    [Fact]
    public void ARuleOnNeededAsConstantBlocksOnlyTheConstsNothingNeeds()
    {
        var sources = new Dictionary<string, string>(System.StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };
        var analysis = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-const-rule"), sources, new CompileSettings());
        const string rule = /*lang=json,strict*/ """
            {
                "id": "CR19",
                "language": "csharp",
                "for": "field",
                "severity": "block",
                "title": "A const nothing needs as a constant is static readonly",
                "where": { "isConst": true },
                "require": { "neededAsConstant": true }
            }
            """;

        var findings = new MeaningHarness().RuleFindings(MeaningSettings.Rules(rule), analysis);

        // Constants.cs holds First, Second, Named and Plain: the other consts are needed
        Assert.Equal(4, findings.Count);
        Assert.All(findings, finding => Assert.Equal("CR19", finding.RuleId));
    }

    [Fact]
    public void AddingARuleOnNeededAsConstantRequiresTheCoverageVersion()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {

            var added = fixture.Commands.Run("rules", "add", "R", "--for", "field", "--title", "Rule", "--require", "neededAsConstant=true");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }
}