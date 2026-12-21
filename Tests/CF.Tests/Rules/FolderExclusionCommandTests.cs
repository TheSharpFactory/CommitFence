using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Adapters.Machine;
using CF.Core.Code;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Languages.CSharp;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// The command line's <c>settings exclude-folder</c>, <c>settings include-folder</c> and the excluded folders that
/// <c>settings show</c> lists: what each saves, what it says, and what it refuses.
/// </summary>
public sealed class FolderExclusionCommandTests
{
    private static string Shared { get; } = "shared.json";
    private static string SharedFile { get; } = "{ \"rules\": [ " + RulesFixture.BracedIfRule + " ] }\n";
    private static string Empty { get; } = /*lang=json,strict*/ "{ \"rules\": [] }";
    private static string Exclude { get; } = "exclude-folder";
    private static string Include { get; } = "include-folder";

    private static readonly string[] _anyDepth = new string[] { "**/Generated" };
    private static readonly string[] _both = new string[] { "**/Generated", "src/Generated" };
    private static readonly string[] _literal = new string[] { "src/Generated" };
    private static readonly string[] _byCase = new string[] { "src/Generated", "src/generated" };
    private static readonly string[] _ownRuleIds = new string[] { "TEAM011" };
    private static readonly string[] _sharedIds = new string[] { Shared };

    /// <summary>
    /// Excluding saves each pattern after the ones already saved, including removes it again, and each says what it did.
    /// </summary>
    [Fact]
    public void ExcludeAndIncludeSaveTheFolderAndConfirmIt()
    {
        using(var fixture = new RulesFixture(Empty))
        {
            var anyDepth = Run(fixture, Exclude, "**/Generated");
            var literal = Run(fixture, Exclude, "src/Generated");

            Assert.Equal(ExitCode.Passed, anyDepth.ExitCode);
            Assert.Equal("Excluded folder '**/Generated': review --all and folder reviews in the app now leave it out." + Environment.NewLine, anyDepth.Output);
            Assert.Equal(ExitCode.Passed, literal.ExitCode);
            Assert.Equal(_both, fixture.Settings().ExcludeFolders);

            var included = Run(fixture, Include, "src/Generated");

            Assert.Equal(ExitCode.Passed, included.ExitCode);
            Assert.Equal("Removed the exclusion 'src/Generated'. Other saved exclusions still apply." + Environment.NewLine, included.Output);
            Assert.Equal(_anyDepth, fixture.Settings().ExcludeFolders);
        }
    }

    /// <summary>
    /// Excluding a pattern already saved, or including one that is not, says so and leaves the file byte for byte.
    /// </summary>
    [Fact]
    public void ASavedPatternOrAnAbsentOneChangesNothing()
    {
        using(var fixture = new RulesFixture(Empty))
        {
            Assert.Equal(ExitCode.Passed, Run(fixture, Exclude, "**/Generated").ExitCode);
            var before = fixture.SettingsBytes();
            var again = Run(fixture, Exclude, "**/Generated");
            var absent = Run(fixture, Include, "src/Generated");

            Assert.Equal(ExitCode.Passed, again.ExitCode);
            Assert.Equal("The folder '**/Generated' is already excluded. Nothing changed." + Environment.NewLine, again.Output);
            Assert.Equal(ExitCode.Passed, absent.ExitCode);
            Assert.Equal("The folder 'src/Generated' is not a saved exclusion. Nothing changed." + Environment.NewLine, absent.Output);
            Assert.Equal(before, fixture.SettingsBytes());
        }
    }

    /// <summary>
    /// A pattern is normalized before it is saved and compared, and patterns that differ only in case are both kept.
    /// </summary>
    [Fact]
    public void ThePatternIsNormalizedAndComparedOrdinally()
    {
        using(var fixture = new RulesFixture(Empty))
        {
            var saved = Run(fixture, Exclude, "src\\Generated\\");
            var trailing = Run(fixture, Exclude, "src/Generated/");

            Assert.Contains("'src/Generated'", saved.Output, StringComparison.Ordinal);
            Assert.Contains("already excluded", trailing.Output, StringComparison.Ordinal);
            Assert.Equal(_literal, fixture.Settings().ExcludeFolders);

            Assert.Equal(ExitCode.Passed, Run(fixture, Exclude, "src/generated").ExitCode);
            Assert.Equal(_byCase, fixture.Settings().ExcludeFolders);

            Assert.Contains("Removed the exclusion 'src/generated'", Run(fixture, Include, "src\\generated").Output, StringComparison.Ordinal);
            Assert.Equal(_literal, fixture.Settings().ExcludeFolders);
        }
    }

    /// <summary>
    /// Including removes only the saved pattern it names: another pattern that covers the same folder stays saved.
    /// </summary>
    [Fact]
    public void IncludeRemovesOnlyTheExactSavedPattern()
    {
        using(var fixture = new RulesFixture(Empty))
        {
            Run(fixture, Exclude, "**/Generated");
            Run(fixture, Exclude, "src/Generated");

            Assert.Contains("is not a saved exclusion", Run(fixture, Include, "Generated").Output, StringComparison.Ordinal);
            Assert.Equal(_both, fixture.Settings().ExcludeFolders);

            Run(fixture, Include, "**/Generated");
            Assert.Equal(_literal, fixture.Settings().ExcludeFolders);
        }
    }

    /// <summary>
    /// A pattern that is not a folder of the repository exits 3 with the reason and writes nothing.
    /// </summary>
    /// <param name="pattern">The pattern given to the command.</param>
    /// <param name="reason">Part of the reason the command gives.</param>
    [Theory]
    [InlineData("", "is empty")]
    [InlineData("/src/Generated", "is rooted")]
    [InlineData("C:/src", "names a drive")]
    [InlineData("src/../Generated", "'.' or '..' segment")]
    [InlineData("src/*.Generated", "holds a wildcard")]
    [InlineData("src//Generated", "empty segment")]
    public void AnInvalidPatternExitsThreeAndWritesNothing(string pattern, string reason)
    {
        using(var fixture = new RulesFixture(Empty))
        {
            var before = fixture.SettingsBytes();
            var excluded = Run(fixture, Exclude, pattern);
            var included = Run(fixture, Include, pattern);

            Assert.Equal(ExitCode.BadSettingsOrUsage, excluded.ExitCode);
            Assert.Contains(reason, excluded.Error, StringComparison.Ordinal);
            Assert.Equal(ExitCode.BadSettingsOrUsage, included.ExitCode);
            Assert.Contains(reason, included.Error, StringComparison.Ordinal);
            Assert.Equal(before, fixture.SettingsBytes());
        }
    }

    /// <summary>
    /// A missing pattern, an extra word, a wrong settings file or a missing one exits 3 and writes nothing.
    /// </summary>
    [Fact]
    public void WrongUseOrWrongSettingsExitThreeAndWriteNothing()
    {
        var invalid = /*lang=json,strict*/ "{ \"strictness\": \"loud\", \"rules\": [] }";

        using(var fixture = new RulesFixture(invalid))
        {
            var missing = fixture.Commands.Run("settings", Exclude);
            var extra = fixture.Commands.Run("settings", Include, "src", "Generated");
            var wrongFile = Run(fixture, Exclude, "src/Generated");

            Assert.Equal(ExitCode.BadSettingsOrUsage, missing.ExitCode);
            Assert.Contains("settings exclude-folder <pattern>", missing.Error, StringComparison.Ordinal);
            Assert.Equal(ExitCode.BadSettingsOrUsage, extra.ExitCode);
            Assert.Equal(ExitCode.BadSettingsOrUsage, wrongFile.ExitCode);
            Assert.Contains("Strictness must be", wrongFile.Error, StringComparison.Ordinal);
            Assert.Equal(invalid, fixture.SettingsText());

            File.Delete(fixture.SettingsPath);
            var noFile = Run(fixture, Exclude, "src/Generated");

            Assert.Equal(ExitCode.BadSettingsOrUsage, noFile.ExitCode);
            Assert.Contains("does not exist", noFile.Error, StringComparison.Ordinal);
            Assert.False(File.Exists(fixture.SettingsPath));
        }
    }

    /// <summary>
    /// Show lists the saved patterns after the strictness, and prints exactly what it did before when none is saved.
    /// </summary>
    [Fact]
    public void ShowListsTheExclusionsAndIsUnchangedWithoutThem()
    {
        using(var fixture = new RulesFixture(Empty))
        {
            var plain = fixture.Commands.Run("settings", "show");

            Run(fixture, Exclude, "**/Generated");
            Run(fixture, Exclude, "src/Generated");
            var listed = fixture.Commands.Run("settings", "show");
            var lines = "Excluded folders (review --all and folder reviews in the app leave them out):" + Environment.NewLine
                + "  **/Generated" + Environment.NewLine + "  src/Generated" + Environment.NewLine;

            Assert.Equal(ExitCode.Passed, plain.ExitCode);
            Assert.DoesNotContain("Excluded folders", plain.Output, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Passed, listed.ExitCode);
            Assert.Equal(plain.Output + lines, listed.Output);

            Run(fixture, Include, "**/Generated");
            Run(fixture, Include, "src/Generated");
            Assert.Equal(plain.Output, fixture.Commands.Run("settings", "show").Output);
        }
    }

    /// <summary>
    /// Excluding and including keep the strictness, structure, the repository's own rules, extends and the shared rule file
    /// it names. The requires the file declares stays as written after excluding and after including.
    /// </summary>
    [Fact]
    public void ChangesKeepTheOtherSettingsAndTheSharedLayer()
    {
        var text = "{ \"requires\": \"1.0.0.8\", \"strictness\": \"strict\", \"extends\": [\"" + Shared + "\"], \"rules\": ["
            + RulesFixture.MethodRule + "], \"structure\": { \"modules\": { \"core\": [\"folder:Core\"] }, \"directions\": {} } }";

        using(var fixture = new RulesFixture(text))
        {
            fixture.Write(Shared, SharedFile);
            var before = ReadAt(fixture.SettingsPath);

            Assert.Equal(ExitCode.Passed, Run(fixture, Exclude, "**/Generated").ExitCode);
            var excluded = ReadAt(fixture.SettingsPath);

            Assert.Equal(_anyDepth, excluded.ExcludeFolders);
            Assert.Equal("1.0.0.8", excluded.Requires);
            Assert.Contains("\"requires\": \"1.0.0.8\"", fixture.SettingsText(), StringComparison.Ordinal);
            AssertKept(before, excluded);
            Assert.Equal(SharedFile, File.ReadAllText(Path.Combine(fixture.Folder, Shared)));

            using(var saved = JsonDocument.Parse(fixture.SettingsText()))
            {
                Assert.Equal(_sharedIds, Texts(saved.RootElement.GetProperty("extends"), null));
                Assert.Equal(_ownRuleIds, Texts(saved.RootElement.GetProperty("rules"), "id"));
            }

            Assert.Equal(ExitCode.Passed, Run(fixture, Include, "**/Generated").ExitCode);
            var included = ReadAt(fixture.SettingsPath);

            Assert.Empty(included.ExcludeFolders);
            Assert.Equal("1.0.0.8", included.Requires);
            Assert.Contains("\"requires\": \"1.0.0.8\"", fixture.SettingsText(), StringComparison.Ordinal);
            AssertKept(before, included);
            Assert.DoesNotContain("excludeFolders", fixture.SettingsText(), StringComparison.Ordinal);
        }
    }

    private static CommandResult Run(RulesFixture fixture, string word, string pattern)
    {
        return fixture.Commands.Run("settings", word, pattern);
    }

    private static void AssertKept(RuleSettings before, RuleSettings after)
    {
        Assert.Equal(before.ConfiguredStrictness, after.ConfiguredStrictness);
        Assert.Equal(before.Structure.Describe(), after.Structure.Describe());
        Assert.Equal(before.Extends, after.Extends);
        Assert.Equal(RuleIds(before), RuleIds(after));
    }

    private static List<string> RuleIds(RuleSettings settings)
    {
        var ids = new List<string>();

        foreach(var rule in settings.Rules)
        {
            ids.Add(rule.Id + (rule.SharedFrom == null ? string.Empty : " from " + rule.SharedFrom));
        }

        return ids;
    }

    private static List<string> Texts(JsonElement array, string property)
    {
        var texts = new List<string>();

        foreach(var item in array.EnumerateArray())
        {
            texts.Add(property == null ? item.GetString() : item.GetProperty(property).GetString());
        }

        return texts;
    }

    private static RuleSettings ReadAt(string settingsPath)
    {
        var languages = new List<ILanguage> { new CSharpLanguage(new FakeDotnet(), new SystemFileSystem()) };

        return new SettingsFile(new SystemFileSystem(), new SettingsReader(languages)).Read(settingsPath);
    }
}