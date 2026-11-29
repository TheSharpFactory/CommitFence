using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Review;
using CF.Tests.Meaning.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>Whether a const field is needed as a constant, as the build says.</summary>
public sealed class ConstFieldMeaningTests
{
    private static readonly string[] _extraSymbols = new string[] { "EXTRA" };
    private static readonly string[] _expectedNames = new string[] { "Always", "Value" };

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

    private static string ConstRule { get; } = /*lang=json,strict*/ """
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

    private static readonly FrozenDictionary<string, bool> _expected = new Dictionary<string, bool>(StringComparer.Ordinal)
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
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>The build identifies fields needed in constant expressions, including uses from another file.</summary>
    [Fact]
    public void AConstIsNeededWhereTheLanguageAsksForAConstantEvenFromAnotherFile()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };

        var artifacts = BuildChecksFixture.Read(sources, Constants, new CompileSettings());

        var fields = BuildChecksFixture.OfType(artifacts, "field");

        Assert.Equal(_expected.Count, fields.Count);

        foreach(var field in fields)
        {
            Assert.Equal(_expected[BuildChecksFixture.Text(field, "name")], BuildChecksFixture.Flag(field, "neededAsConstant"));
        }
    }

    /// <summary>A reference inside nameof leaves the field free to become static readonly.</summary>
    [Fact]
    public void ANameInsideNameofIsNotAUse()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };

        var artifacts = BuildChecksFixture.Read(sources, Constants, new CompileSettings());

        var named = NamedField(BuildChecksFixture.OfType(artifacts, "field"), "Named");

        Assert.False(BuildChecksFixture.Flag(named, "neededAsConstant"));
    }

    /// <summary>A chain of const initializers needs constants only when its last member does.</summary>
    [Fact]
    public void AChainOfConstsIsNeededOnlyWhenItsLastLinkIs()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };

        var artifacts = BuildChecksFixture.Read(sources, Constants, new CompileSettings());

        // First and Second: nothing uses Second; Third and Fourth: Fourth is a case label, and its initializer needs Third
        var fields = BuildChecksFixture.OfType(artifacts, "field");

        Assert.False(BuildChecksFixture.Flag(NamedField(fields, "First"), "neededAsConstant"));
        Assert.False(BuildChecksFixture.Flag(NamedField(fields, "Second"), "neededAsConstant"));
        Assert.True(BuildChecksFixture.Flag(NamedField(fields, "Third"), "neededAsConstant"));
        Assert.True(BuildChecksFixture.Flag(NamedField(fields, "Fourth"), "neededAsConstant"));
    }

    /// <summary>A declaration with several const fields needs constants when one of those fields does.</summary>
    [Fact]
    public void ADeclarationOfSeveralConstsIsNeededWhenAnyOfThemIs()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };

        var artifacts = BuildChecksFixture.Read(sources, Constants, new CompileSettings());

        // Mate is a case label; Pair is declared with it
        var pair = NamedField(BuildChecksFixture.OfType(artifacts, "field"), "Pair");

        Assert.Equal(2, pair.FindProperty("variables").Value.Number);
        Assert.True(BuildChecksFixture.Flag(pair, "neededAsConstant"));
    }

    /// <summary>A fixed buffer needs its size as a constant and leaves other fields free to change.</summary>
    [Fact]
    public void AFixedSizeBufferNeedsItsSizeAsAConstant()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { ["Buffer.cs"] = Fixed };

        var artifacts = BuildChecksFixture.Read(sources, "Buffer.cs", new CompileSettings { AllowUnsafe = true });

        var fields = BuildChecksFixture.OfType(artifacts, "field");

        Assert.True(BuildChecksFixture.Flag(NamedField(fields, "Size"), "neededAsConstant"));
        Assert.False(BuildChecksFixture.Flag(NamedField(fields, "Unused"), "neededAsConstant"));
        Assert.False(BuildChecksFixture.Flag(NamedField(fields, "Data"), "neededAsConstant"));
    }

    /// <summary>An initializer for a local const requires the field it references to be constant.</summary>
    [Fact]
    public void ALocalConstCannotBeWrittenWithoutAConstant()
    {
        var artifacts = BuildChecksFixture.Read("Example.cs", LocalConst);

        var limit = Assert.Single(BuildChecksFixture.OfType(artifacts, "field"));

        Assert.True(BuildChecksFixture.Flag(limit, "neededAsConstant"));
    }

    /// <summary>The artifacts omit an uncompiled const and keep the compiled non-const field.</summary>
    [Fact]
    public void AConstThatNoBuildCompiledIsLeftOutAndAFieldThatIsNotConstIsKept()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { ["Example.cs"] = SwitchedOff };
        var analysis = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-const-off"), sources, new CompileSettings());

        var artifacts = BuildChecksFixture.Read(sources, "Example.cs", new MeaningAnalysis[] { analysis }, _extraSymbols);

        var fields = BuildChecksFixture.OfType(artifacts, "field");
        var names = new List<string>(fields.Count);

        foreach(var field in fields)
        {
            names.Add(BuildChecksFixture.Text(field, "name"));
        }

        Assert.Equal(_expectedNames, names);

        var value = NamedField(fields, "Value");

        Assert.False(BuildChecksFixture.Flag(value, "neededAsConstant"));
    }

    /// <summary>The constant requirement rule blocks the four const fields that can become static readonly.</summary>
    [Fact]
    public void ARuleOnNeededAsConstantBlocksOnlyTheConstsNothingNeeds()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal) { [Constants] = ConstantsSource, [Users] = UsersSource };
        var analysis = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-const-rule"), sources, new CompileSettings());

        var findings = new MeaningHarness().RuleFindings(MeaningSettings.Rules(ConstRule), analysis);

        // Constants.cs holds First, Second, Named and Plain: the other consts are needed
        Assert.Equal(4, findings.Count);

        foreach(var finding in findings)
        {
            Assert.Equal("CR19", finding.RuleId);
        }
    }

    /// <summary>Adding a rule for constant requirements records the required coverage version.</summary>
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

    private static Artifact NamedField(IReadOnlyList<Artifact> fields, string name)
    {
        var matches = new List<Artifact>();

        foreach(var field in fields)
        {
            if(string.CompareOrdinal(BuildChecksFixture.Text(field, "name"), name) == 0)
                matches.Add(field);
        }

        return Assert.Single(matches);
    }
}