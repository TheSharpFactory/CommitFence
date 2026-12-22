using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CF.Adapters.Machine;
using CF.Core.Code;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Texts;
using CF.Languages.CSharp.EditorConfig;
using CF.Languages.CSharp.Toolchain;
using CF.Tests.Review.Support;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// The rules that the repository's .editorconfig sets for the compiler, as the commands list, show and refuse to change them.
/// </summary>
public sealed class FileRulesTests
{
    private static string EditorConfig { get; } = """
        root = true

        [*.vb]
        dotnet_diagnostic.VB0001.severity = error

        [*.{cs,vb}]
        dotnet_diagnostic.CA1000.severity = warning
        dotnet_diagnostic.IDE0005.severity = suggestion
        dotnet_diagnostic.ZZ1002.severity = none # trailing title
        # comment above title
        dotnet_diagnostic.ZZ1003.severity = silent
        # the comment above loses to the trailing one
        dotnet_diagnostic.ZZ1004.severity = warning ; trailing wins
        DOTNET_DIAGNOSTIC.ca1050.SEVERITY=Error
        dotnet_diagnostic.CA1052.severity: none
        dotnet_diagnostic.ZZ1007.severity = warning
        dotnet_diagnostic.ZZ1007.severity = error

        [*]
        dotnet_diagnostic.CA1000.severity = error

        [src/**.cs]
        dotnet_diagnostic.ZZ1005.severity = error

        [tests/**.cs]
        dotnet_diagnostic.ZZ1006.severity = error

        """;

    private static readonly string _settings = "{ \"rules\": [ " + RulesFixture.BracedIfRule + " ] }";
    private static readonly string[] _expectedListedIds = new string[] { "CA1000", "CA1052", "IDE0005", "ZZ1002", "ZZ1003", "ZZ1004", "ZZ1005", "ZZ1007", "ca1050" };
    private static readonly string[] _severityWords = new string[] { "error", "Warning", "suggestion", "none", "silent", "default", "bogus", string.Empty };
    private static readonly string[] _expectedSeverityDescriptions = new string[] { "error:On:Block", "Warning:On:Warn", "suggestion:On:Warn", "none:Off:", "silent:Off:", "default:OwnDefault:", "bogus:NotUnderstood:", ":NotUnderstood:" };
    private static readonly string[][] _readOnlyAttempts = new string[][]
    {
        new string[] { "rules", "disable", "CA1000" },
        new string[] { "rules", "severity", "CA1000", "block" },
        new string[] { "rules", "set", "CA1000", "--title", "x" },
        new string[] { "rules", "remove", "CA1000" },
        new string[] { "rules", "copy", "CA1000", "TEAM099" },
        new string[] { "rules", "try", "CA1000" }
    };

    /// <summary>
    /// SDK availability flags for listing tests.
    /// </summary>
    public static TheoryData<bool> Sdks { get; } = new TheoryData<bool> { true, false };

    private static readonly ConfigListingCase[] _configCases = new ConfigListingCase[]
    {
        new ConfigListingCase { Name = "there is no .editorconfig", IsDenied = false, Expected = "no .editorconfig" },
        new ConfigListingCase { Name = "the .editorconfig cannot be read", IsDenied = true, Expected = ".editorconfig" }
    };

    /// <summary>
    /// Missing and unreadable <c>.editorconfig</c> listing case names.
    /// </summary>
    /// <returns>The test case names.</returns>
    public static TheoryData<string> Configs()
    {
        return NamedCases.Names(_configCases);
    }

    private static RulesFixture CreateFixture(FakeSdk sdk, bool isSdkAvailable)
    {
        var fixture = new RulesFixture(_settings, sdk.Runner(isSdkAvailable));

        fixture.Write(".editorconfig", EditorConfig);
        fixture.Write("src/x.cs", "class X { }\n");
        fixture.Write("sub/.editorconfig", "root = false\n");

        return fixture;
    }

    private static int LineOf(string marker, int occurrence = 1)
    {
        var lines = TextPieces.LinesOf(EditorConfig);
        var seen = 0;

        for(var i = 0; i < lines.Count; i++)
        {
            if(!lines[i].Contains(marker, StringComparison.Ordinal))
                continue;

            seen++;

            if(seen == occurrence)
                return i + 1;
        }

        throw new InvalidOperationException("Marker not found in EditorConfig: " + marker);
    }

    private static string ListLine(string output, string id)
    {
        var matches = new List<string>();
        var prefix = id + " ";

        foreach(var line in TextPieces.LinesOf(output))
        {
            if(line.StartsWith(prefix, StringComparison.Ordinal))
                matches.Add(line);
        }

        return Assert.Single(matches);
    }

    private static void AssertLine(string output, string id, params string[] parts)
    {
        var line = ListLine(output, id);

        foreach(var part in parts)
        {
            Assert.Contains(part, line, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The parser keeps each diagnostic's section, severity text, comments and source lines in file order.
    /// </summary>
    [Fact]
    public void ParserKeepsDiagnosticSettingsWithTheirSectionsAndComments()
    {
        var text = """
            root = true

            [ src/file[AB]\#*.cs ] # source files
            csharp_style_var_elsewhere = true:suggestion
            # Prefer file-scoped namespaces
            DOTNET_DIAGNOSTIC.ide0161.SEVERITY: warning ; File-scoped namespace
            # Review the default severity

            dotnet_diagnostic.CA1822.severity =

            [tests/*.cs]
            dotnet_diagnostic.CA1822.severity = pending #
            """;
        var expected = new EditorConfigSetting[]
        {
            new EditorConfigSetting("ide0161", 6)
            {
                Section = @"src/file[AB]\#*.cs",
                Value = "warning",
                TrailingComment = "File-scoped namespace",
                CommentAbove = "Prefer file-scoped namespaces",
                Header = 3
            },
            new EditorConfigSetting("CA1822", 9)
            {
                Section = @"src/file[AB]\#*.cs",
                Value = string.Empty,
                Header = 3
            },
            new EditorConfigSetting("CA1822", 12)
            {
                Section = "tests/*.cs",
                Value = "pending",
                TrailingComment = string.Empty,
                Header = 11
            }
        };

        var settings = EditorConfigParser.Parse(text);

        Assert.Equal(expected, settings);
    }

    /// <summary>
    /// Scoped <c>.editorconfig</c> rules preserve their main line and applicable exception lines.
    /// </summary>
    /// <param name="settings">Comma-separated <c>pattern:severity</c> entries.</param>
    /// <param name="main">The expected 1-based line of the main setting, or <c>null</c>.</param>
    /// <param name="exceptions">The expected comma-separated 1-based lines of retained exceptions.</param>
    [Theory]
    [InlineData("*.cs:error,tests/*.cs:warning", 2, "4")]
    [InlineData("*.cs:error,tests/*.cs:warning,*.g.cs:none,*.old.cs:none", 2, "4,6,8")]
    [InlineData("*.cs:none,tests/*.cs:error", 2, "4")]
    [InlineData("tests/*.cs:suggestion", null, "2")]
    [InlineData("*.cs:error,tests/*.cs:error", 2, "")]
    public void ScopedSettingsKeepTheMainAndApplicableExceptions(string settings, int? main, string exceptions)
    {
        using(var fixture = new RulesFixture(_settings))
        {
            var rule = ScopedRule(fixture, settings);

            Assert.Equal(main, rule.Line);
            Assert.Equal(exceptions, string.Join(",", ExceptionLines(rule.Exceptions)));
        }
    }

    /// <summary>
    /// Matching a repository path selects the last matching scoped place in the file.
    /// </summary>
    [Fact]
    public void LastMatchingPlaceDecidesThePath()
    {
        using(var fixture = new RulesFixture(_settings))
        {
            var rule = ScopedRule(fixture, "*.cs:error,tests/*.cs:warning,*.g.cs:error");

            Assert.Equal(2, PathLine(rule, "src/C.cs"));
            Assert.Equal(4, PathLine(rule, "tests/C.cs"));
            Assert.Equal(6, PathLine(rule, "tests/C.g.cs"));
        }
    }

    /// <summary>
    /// Both <c>rules list</c> and <c>rules show</c> describe the main place and every exception in file order.
    /// </summary>
    [Fact]
    public void CommandsDescribeEachPlaceInTheFile()
    {
        using(var sdk = new FakeSdk())
        {
            using(var fixture = new RulesFixture(_settings, sdk.Runner(true)))
            {
                ScopedRule(fixture, "*.cs:error,tests/*.cs:warning,*.g.cs:none");
                var list = fixture.Commands.Run("rules", "list");
                var detail = fixture.Commands.Run("rules", "show", "ZZ1000");
                var listLines = TextLines.NonEmpty(list.Output);

                Assert.Equal(ExitCode.Passed, list.ExitCode);
                Assert.Equal(ExitCode.Passed, detail.ExitCode);
                Assert.Equal(new List<string>
                {
                    ".editorconfig: 1 rule", "ZZ1000  on              blocks  Test analyzer  line 2",
                    "        warns for tests/*.cs, line 4", "        off for *.g.cs, line 6"
                }, listLines.GetRange(listLines.Count - 4, 4));
                Assert.Equal(new List<string>
                {
                    "ZZ1000  Test analyzer", "  setting:  'error'", "  severity: block",
                    "  status:   blocks for all C# files; 2 other lines set it for some files",
                    "  file:     .editorconfig, line 2",
                    "  source:   set in .editorconfig; the product does not change that file",
                    "  lines:    3 lines set this rule; a later line overrides an earlier one",
                    "            blocks for all C# files, line 2 ('error')",
                    "            warns for tests/*.cs, line 4 ('warning')",
                    "            off for *.g.cs, line 6 ('none')"
                }, TextLines.NonEmpty(detail.Output));
            }
        }
    }

    /// <summary>
    /// The status of <c>rules show</c> names the main setting for all files of the language, then how many other lines set
    /// the rule for some files, whatever the main setting is or when there is none.
    /// </summary>
    /// <param name="strictness">The strictness the settings file sets.</param>
    /// <param name="settings">Comma-separated <c>pattern:severity</c> entries.</param>
    /// <param name="status">The expected status line.</param>
    [Theory]
    [InlineData("quiet", "*.cs:suggestion,tests/*.cs:error,*.g.cs:warning", "off under the current strictness for all C# files; 2 other lines set it for some files")]
    [InlineData("standard", "*.cs:default,tests/*.cs:error", "the rule's own default for all C# files; 1 other line sets it for some files")]
    [InlineData("standard", "tests/*.cs:error,*.g.cs:warning", "not set for all C# files; 2 lines set it for some files")]
    public void ShowStatesTheMainSettingAndCountsTheOtherLines(string strictness, string settings, string status)
    {
        using(var sdk = new FakeSdk())
        {
            using(var fixture = new RulesFixture($"{{\"strictness\":\"{strictness}\",\"rules\":[]}}", sdk.Runner(true)))
            {
                ScopedRule(fixture, settings);

                var detail = fixture.Commands.Run("rules", "show", "ZZ1000");

                Assert.Equal(ExitCode.Passed, detail.ExitCode);
                Assert.Contains("  status:   " + status + Environment.NewLine, detail.Output, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// Listing applies strictness mapping to the main setting and each scoped exception.
    /// </summary>
    [Fact]
    public void ListMapsTheMainSettingAndEachException()
    {
        using(var sdk = new FakeSdk())
        {
            using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"strictness":"strict","rules":[]}""", sdk.Runner(true)))
            {
                ScopedRule(fixture, "*.cs:error,tests/*.cs:warning,*.g.cs:none");

                var result = fixture.Commands.Run("rules", "list");

                Assert.Equal(ExitCode.Passed, result.ExitCode);
                AssertLine(result.Output, "ZZ1000", "on", "blocks", "line 2");
                Assert.Contains("blocks for tests/*.cs, line 4", result.Output, StringComparison.Ordinal);
                Assert.Contains("off for *.g.cs, line 6", result.Output, StringComparison.Ordinal);
            }
        }
    }

    private static FileRule ScopedRule(RulesFixture fixture, string settings)
    {
        var builder = new StringBuilder();
        var remaining = settings.AsSpan();

        while(true)
        {
            var comma = remaining.IndexOf(',');
            var pair = comma < 0 ? remaining : remaining.Slice(0, comma);
            var colon = pair.IndexOf(':');
            var pattern = pair.Slice(0, colon).ToString();
            var severity = pair.Slice(colon + 1).ToString();

            if(builder.Length > 0)
                builder.Append('\n');

            builder.Append('[').Append(pattern).Append("]\ndotnet_diagnostic.ZZ1000.severity = ").Append(severity);

            if(comma < 0)
                break;

            remaining = remaining.Slice(comma + 1);
        }

        fixture.Write(".editorconfig", builder.ToString());
        fixture.Write("tests/C.g.cs", string.Empty);
        fixture.Write("tests/C.old.cs", string.Empty);
        var reader = new EditorConfigRules(new SystemFileSystem(), new DotnetTool(new FakeDotnet()));

        return Assert.Single(reader.Read(fixture.Folder).Rules);
    }

    /// <summary>
    /// Listing orders team rules before sorted file rules, ignores inapplicable sections, and selects the best available title.
    /// </summary>
    /// <param name="isSdkAvailable">Whether the fake SDK provides analyzer titles.</param>
    [Theory]
    [MemberData(nameof(Sdks))]
    public void ListingUsesTheLastApplicableSettingAndBestAvailableTitle(bool isSdkAvailable)
    {
        using(var sdk = new FakeSdk())
        {
            using(var fixture = CreateFixture(sdk, isSdkAvailable))
            {
                var result = fixture.Commands.Run("rules", "list");

                Assert.Equal(ExitCode.Passed, result.ExitCode);

                // the team's rule first, then the file's rules, in the order of their ids as plain character codes
                var lines = TextPieces.LinesOf(result.Output);
                var ids = ExtractRuleIds(lines);

                Assert.StartsWith("TEAM010", lines[0], StringComparison.Ordinal);
                Assert.Contains(".editorconfig: 9 rules", lines);
                Assert.Equal(_expectedListedIds, ids);

                // a section that matches no file, or no file of the repository, lists nothing; the later of two sections and of two lines wins, with its own line
                Assert.DoesNotContain("VB0001", result.Output, StringComparison.Ordinal);
                Assert.DoesNotContain("ZZ1006", result.Output, StringComparison.Ordinal);
                AssertLine(result.Output, "CA1000", "blocks", $"line {LineOf("CA1000", 2)}");
                AssertLine(result.Output, "ZZ1007", "blocks", $"line {LineOf("ZZ1007", 2)}");
                AssertLine(result.Output, "ZZ1005", "not set");
                AssertLine(result.Output, "ca1050", "blocks");
                AssertLine(result.Output, "CA1052", "off");
                AssertLine(result.Output, "IDE0005", "warns");

                // an ID with no SDK title keeps its effect and says that CommitFence has no description of it
                Assert.Contains(FileRule.UndescribedIdNote, result.Output, StringComparison.Ordinal);
                var undescribed = fixture.Commands.Run("rules", "show", "ZZ1004");

                Assert.Contains("  status:   on" + Environment.NewLine, undescribed.Output, StringComparison.Ordinal);
                Assert.Contains("note:     " + FileRule.UndescribedIdNote, undescribed.Output, StringComparison.Ordinal);

                // the title: the SDK's when there is one, else the comment after the setting, else the comment above it
                AssertLine(result.Output, "ZZ1002", "trailing title");
                AssertLine(result.Output, "ZZ1003", "comment above title");
                AssertLine(result.Output, "ZZ1004", "trailing wins");
                Assert.Equal(isSdkAvailable, ListLine(result.Output, "CA1000").Contains("Do not declare static members on generic types", StringComparison.Ordinal));
                Assert.Equal(isSdkAvailable, ListLine(result.Output, "IDE0005").Contains("Remove unnecessary using directives", StringComparison.Ordinal));
                Assert.DoesNotContain("older title", result.Output, StringComparison.Ordinal);

                // a file of the same name in a sub-folder is not read, and the listing says so
                Assert.Contains("1 .editorconfig file in sub-folders is not read.", lines);
            }
        }
    }

    /// <summary>
    /// Unknown analyzer identifiers receive the undescribed note, while compiler and known SDK identifiers do not.
    /// </summary>
    /// <param name="id">The diagnostic identifier to check.</param>
    /// <param name="undescribed">Whether the undescribed note is expected.</param>
    [Theory]
    [InlineData("CS0168", false)]
    [InlineData("ZZ9999", true)]
    [InlineData("CA1000", false)]
    public void OnlyAnIdWithNoTitleThatTheBuildMayNotReportIsUndescribed(string id, bool undescribed)
    {
        using(var sdk = new FakeSdk())
        {
            using(var fixture = new RulesFixture(_settings, sdk.Runner(true)))
            {
                fixture.Write(".editorconfig", $"[*.cs]\ndotnet_diagnostic.{id}.severity = error\n");
                fixture.Write("src/x.cs", "class X { }\n");

                var shown = fixture.Commands.Run("rules", "show", id);

                Assert.Equal(ExitCode.Passed, shown.ExitCode);
                Assert.Contains("  status:   on" + Environment.NewLine, shown.Output, StringComparison.Ordinal);
                Assert.Equal(undescribed, shown.Output.Contains(FileRule.UndescribedIdNote, StringComparison.Ordinal));
            }
        }
    }

    /// <summary>
    /// Standard strictness and file rule state parse all severity words consistently.
    /// </summary>
    [Fact]
    public void SeverityVocabularyDescribesTheEffect()
    {
        var described = new List<string>(_severityWords.Length);

        foreach(var word in _severityWords)
        {
            var effect = Strictness.Standard.EffectOf(word);

            described.Add($"{word}:{FileRulePlace.StateOf(word)}:{effect}");
        }

        Assert.Equal(_expectedSeverityDescriptions, described);
    }

    /// <summary>
    /// Listing distinguishes a missing <c>.editorconfig</c> from an unreadable one.
    /// </summary>
    /// <param name="caseName">The name of the listing case to run.</param>
    [Theory]
    [MemberData(nameof(Configs))]
    public void ListDistinguishesMissingFromUnreadableConfig(string caseName)
    {
        var testCase = NamedCases.Find(_configCases, caseName);

        using(var fixture = new RulesFixture(_settings, null, null, testCase.IsDenied ? new DeniedFileSystem(new SystemFileSystem(), ".editorconfig") : null))
        {
            if(testCase.IsDenied)
                fixture.Write(".editorconfig", "[*.cs]\ndotnet_diagnostic.CA1000.severity = error\n");

            var result = fixture.Commands.Run("rules", "list");

            if(testCase.IsDenied)
            {
                Assert.Equal(ExitCode.BadSettingsOrUsage, result.ExitCode);
                Assert.Equal(string.Empty, result.Output);
                Assert.Contains("cannot be read", result.Error, StringComparison.Ordinal);
                Assert.Contains(testCase.Expected, result.Error, StringComparison.Ordinal);
            }
            else
            {
                Assert.Equal(ExitCode.Passed, result.ExitCode);
                Assert.Contains("TEAM010", result.Output, StringComparison.Ordinal);
                Assert.Contains(testCase.Expected, result.Output, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// Compiler and analyzer rules are shown case-insensitively and every mutating command refuses to edit <c>.editorconfig</c>.
    /// </summary>
    [Fact]
    public void CompilerRuleIsDiscoverableAndReadOnly()
    {
        using(var sdk = new FakeSdk())
        {
            using(var fixture = CreateFixture(sdk, true))
            {
                var settingsBefore = fixture.SettingsBytes();
                var editorConfigBefore = File.ReadAllBytes(Path.Combine(fixture.Folder, ".editorconfig"));
                var winningLine = LineOf("CA1000", 2);

                // found by its id in any case, with the file and the line that decide it and the title the SDK gives it
                var shown = fixture.Commands.Run("rules", "show", "ca1000");

                Assert.Equal(ExitCode.Passed, shown.ExitCode);
                Assert.Contains("Do not declare static members on generic types", shown.Output, StringComparison.Ordinal);
                Assert.Contains($".editorconfig, line {winningLine}", shown.Output, StringComparison.Ordinal);
                Assert.Contains("'error'", shown.Output, StringComparison.Ordinal);

                // every way to change it is refused where the setting is, and nothing is written
                foreach(var attempt in _readOnlyAttempts)
                {
                    var refused = fixture.Commands.Run(attempt);

                    Assert.Equal(ExitCode.BadSettingsOrUsage, refused.ExitCode);
                    Assert.Equal(string.Empty, refused.Output);
                    Assert.Contains($".editorconfig, line {winningLine}", refused.Error, StringComparison.Ordinal);
                }

                Assert.Equal(settingsBefore, fixture.SettingsBytes());
                Assert.Equal(editorConfigBefore, File.ReadAllBytes(Path.Combine(fixture.Folder, ".editorconfig")));
            }
        }
    }

    private static List<string> ExceptionLines(IReadOnlyList<FileRulePlace> exceptions)
    {
        var lines = new List<string>(exceptions.Count);

        foreach(var place in exceptions)
        {
            lines.Add(place.Line.ToString(CultureInfo.InvariantCulture));
        }

        return lines;
    }

    private static int PathLine(FileRule rule, string path)
    {
        var place = rule.ForPath(path);

        Assert.NotNull(place);
        return place.Line;
    }

    private static List<string> ExtractRuleIds(List<string> lines)
    {
        var ids = new List<string>();

        foreach(var line in lines)
        {
            if(line.Length == 0 || !char.IsLetter(line[0]) || line.StartsWith("TEAM010", StringComparison.Ordinal))
                continue;

            var span = line.AsSpan();
            var space = span.IndexOf(' ');

            ids.Add(space < 0 ? line : span.Slice(0, space).ToString());
        }

        return ids;
    }
}