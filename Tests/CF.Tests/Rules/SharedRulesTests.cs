using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
/// One shared rule file for many repositories: what the repository file's extends merges in, what a save writes back, and
/// what may and may not be changed from the repository.
/// </summary>
public sealed class SharedRulesTests
{
    private const string _shared = "shared.json";
    private const string _ownRule = /*lang=json,strict*/ "{\"id\":\"OWN1\",\"language\":\"csharp\",\"for\":\"method\",\"severity\":\"warn\",\"title\":\"Own rule\",\"require\":{\"lines\":{\"atMost\":40}}}";
    private static string VisibleSource { get; } = "namespace Sample;\n\npublic class Visible\n{\n    public int Run(int v)\n    {\n        if(v > 0) { return 1; }\n\n        return 0;\n    }\n}\n";
    private static readonly string _sharedFile = "{ \"rules\": [ " + RulesFixture.BracedIfRule + ", " + RulesFixture.MethodRule + ", " + RulesFixture.ClockRule + " ] }\n";

    [Fact]
    public void TheRulesInEffectAreTheSharedOnesThenTheRepositorysOwn()
    {
        var replacement = RulesFixture.ClockRule.Replace("Use IClock, not DateTime.Now", "Our own words about the clock", StringComparison.Ordinal);

        using(var fixture = Repository($"{{ \"extends\": [\"{_shared}\"], \"rules\": [ {{ \"id\": \"TEAM011\", \"enabled\": false }}, {replacement}, {_ownRule}, {{ \"id\": \"DROPPED\", \"enabled\": false }} ] }}"))
        {

            var settings = ReadAt(fixture.SettingsPath);

            Assert.Equal(["TEAM010", "TEAM011", "TEAM012", "OWN1"], settings.Rules.Select(rule => rule.Id));
            Assert.Equal(_shared, settings.FindRule("TEAM010").SharedFrom);
            Assert.Equal(["TEAM010", "TEAM012", "OWN1"], settings.ActiveRules.Select(rule => rule.Id));
            Assert.False(settings.FindRule("TEAM011").Enabled);
            Assert.Equal(_shared, settings.FindRule("TEAM011").SharedFrom);
            Assert.Equal("Our own words about the clock", settings.FindRule("TEAM012").Title);
            Assert.Null(settings.FindRule("TEAM012").SharedFrom);
            Assert.Equal(4, settings.Entries.Count);
            Assert.Single(settings.Notes);
            Assert.Contains("DROPPED", settings.Notes[0], StringComparison.Ordinal);

            var listing = fixture.Commands.Run("rules", "list");

            Assert.Equal(ExitCode.Passed, listing.ExitCode);
            Assert.Contains("(from shared.json)", listing.Output, StringComparison.Ordinal);
            Assert.Contains("DROPPED", listing.Output, StringComparison.Ordinal);
            var shown = fixture.Commands.Run("rules", "show", "TEAM010");

            Assert.Contains("shared.json", shown.Output, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void SavingAfterAddingARuleWritesOnlyTheRepositorysOwnEntries()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{_shared}\"], \"rules\": [] }}"))
        {

            var added = fixture.Commands.Run("rules", "add", "OWN1", "--for", "method", "--title", "Own rule", "--require", "lines=40");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            using(var saved = JsonDocument.Parse(fixture.SettingsText()))
            {
                Assert.Equal([_shared], saved.RootElement.GetProperty("extends").EnumerateArray().Select(path => path.GetString()));
                Assert.Equal(["OWN1"], saved.RootElement.GetProperty("rules").EnumerateArray().Select(rule => rule.GetProperty("id").GetString()));
                Assert.Equal("1.0.0.8", saved.RootElement.GetProperty("requires").GetString());
                Assert.Equal(["TEAM010", "TEAM011", "TEAM012", "OWN1"], ReadAt(fixture.SettingsPath).Rules.Select(rule => rule.Id));
            }
        }
    }

    [Fact]
    public void ASharedRuleIsSwitchedFromTheRepositoryButChangedOnlyInItsFile()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{_shared}\"], \"rules\": [] }}"))
        {

            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("rules", "disable", "TEAM010").ExitCode);

            Assert.Contains(/*lang=json,strict*/ "{ \"id\": \"TEAM010\", \"enabled\": false }", fixture.SettingsText(), StringComparison.Ordinal);
            Assert.False(ReadAt(fixture.SettingsPath).FindRule("TEAM010").Enabled);
            Assert.Equal(["TEAM011", "TEAM012"], ReadAt(fixture.SettingsPath).ActiveRules.Select(rule => rule.Id));

            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("rules", "enable", "TEAM010").ExitCode);

            Assert.Empty(ReadAt(fixture.SettingsPath).Entries);
            var before = fixture.SettingsBytes();
            var refused = new string[][] { new string[] { "rules", "severity", "TEAM010", "warn" }, new string[] { "rules", "set", "TEAM010", "--title", "x" }, new string[] { "rules", "remove", "TEAM010" } };

            foreach(var command in refused)
            {
                var outcome = fixture.Commands.Run(command);

                Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
                Assert.Contains("TEAM010 comes from shared.json; change it there, or copy it to a rule of your own", outcome.Error, StringComparison.Ordinal);
                Assert.Equal(before, fixture.SettingsBytes());
            }

            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("rules", "copy", "TEAM010", "OWN2").ExitCode);

            var settings = ReadAt(fixture.SettingsPath);

            Assert.Null(settings.FindRule("OWN2").SharedFrom);
            Assert.Equal("Copy of No braces around a single-line if", settings.FindRule("OWN2").Title);
            Assert.Equal(_shared, settings.FindRule("TEAM010").SharedFrom);
        }
    }

    /// <summary>
    /// Saving a change that changes nothing leaves a file without extends byte for byte as it was.
    /// </summary>
    [Fact]
    public void ASaveOfAFileWithoutExtendsKeepsEveryByte()
    {
        var original = File.ReadAllText(Path.Combine(RepositoryFolder(), "Tests", "CF.Tests", "Rules", "Support", "settings-without-extends.json"));

        using(var fixture = new RulesFixture(original))
        {
            var before = fixture.SettingsBytes();

            var outcome = fixture.Commands.Run("rules", "severity", "TEAM010", "block");

            Assert.Equal(ExitCode.Passed, outcome.ExitCode);
            Assert.Equal(before, fixture.SettingsBytes());
        }
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ "{ \"structure\": { \"modules\": {} }, \"rules\": [] }", "structure")]
    [InlineData(/*lang=json,strict*/ "{ \"strictness\": \"strict\", \"rules\": [] }", "strictness")]
    [InlineData(/*lang=json,strict*/ "{ \"extends\": [\"other.json\"], \"rules\": [] }", "extends")]
    public void ASharedFileHoldsRulesOnlyAndIsRefusedWithItsPath(string sharedText, string key)
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{_shared}\"], \"rules\": [] }}"))
        {
            fixture.Write(_shared, sharedText);

            var exception = Assert.Throws<SettingsException>(() => ReadAt(fixture.SettingsPath));

            Assert.Contains(Path.Combine(fixture.Folder, _shared), exception.Message, StringComparison.Ordinal);
            Assert.Contains(key, exception.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ARuleIdInTwoSharedFilesNamesBothFiles()
    {
        using(var fixture = Repository(/*lang=json,strict*/ "{ \"extends\": [\"shared.json\", \"more.json\"], \"rules\": [] }"))
        {
            fixture.Write("more.json", "{ \"rules\": [ " + RulesFixture.ClockRule + " ] }");

            var exception = Assert.Throws<SettingsException>(() => ReadAt(fixture.SettingsPath));

            Assert.Contains("TEAM012", exception.Message, StringComparison.Ordinal);
            Assert.Contains(Path.Combine(fixture.Folder, _shared), exception.Message, StringComparison.Ordinal);
            Assert.Contains(Path.Combine(fixture.Folder, "more.json"), exception.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ASharedPathThatCannotBeAPathFailsLikeAMissingFile()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ "{ \"extends\": [\"bad\\u0000name.json\"], \"rules\": [] }"))
        {
            fixture.Write("src/Visible.cs", VisibleSource);

            var exception = Assert.Throws<SettingsException>(() => ReadAt(fixture.SettingsPath));
            var listing = fixture.Commands.Run("rules", "list");
            var review = fixture.Commands.Run("review", "--files", "src/Visible.cs");

            Assert.Contains("bad", exception.Message, StringComparison.Ordinal);
            Assert.Contains("not a valid path", exception.Message, StringComparison.Ordinal);
            Assert.Equal(ExitCode.BadSettingsOrUsage, listing.ExitCode);
            Assert.Contains("bad", listing.Error, StringComparison.Ordinal);
            Assert.Equal(ExitCode.BadSettingsOrUsage, review.ExitCode);
            Assert.Contains("bad", review.Error, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ANamedFilesReviewSaysTheSharedFilesAndTheOrphanSwitchBeforeAnyFinding()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{_shared}\"], \"rules\": [ {{ \"id\": \"DROPPED\", \"enabled\": false }} ] }}"))
        {
            fixture.Write("src/Visible.cs", VisibleSource);

            var review = fixture.Commands.Run("review", "--files", "src/Visible.cs");

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            var lines = review.Output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);

            Assert.Contains("Shared rules read from " + Path.Combine(fixture.Folder, _shared), lines[0], StringComparison.Ordinal);
            Assert.Contains("DROPPED", lines[1], StringComparison.Ordinal);
            Assert.Contains("TEAM010", lines[2], StringComparison.Ordinal);
            Assert.Equal(1, review.Output.Split("Shared rules read from", StringSplitOptions.None).Length - 1);
        }
    }

    [Fact]
    public void CopyingASharedRuleOntoItsOwnIdGivesTheSharedRuleMessageAndACopyToANewIdIsAllowed()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{_shared}\"], \"rules\": [] }}"))
        {

            var onto = fixture.Commands.Run("rules", "copy", "TEAM010", "TEAM010");
            var ontoLowerCase = fixture.Commands.Run("rules", "copy", "TEAM010", "team010");
            var fresh = fixture.Commands.Run("rules", "copy", "TEAM010", "OWN2");

            Assert.NotEqual(ExitCode.Passed, onto.ExitCode);
            Assert.Contains($"TEAM010 comes from {_shared}; change it there, or copy it to a rule of your own.", onto.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("already used", onto.Error, StringComparison.Ordinal);
            Assert.Contains($"TEAM010 comes from {_shared}; change it there", ontoLowerCase.Error, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Passed, fresh.ExitCode);
            Assert.Equal(["TEAM010", "TEAM011", "TEAM012", "OWN2"], ReadAt(fixture.SettingsPath).Rules.Select(rule => rule.Id));
        }
    }

    [Fact]
    public void TheReadBackCheckComparesRuleContentsNotOnlyIds()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{_shared}\"], \"rules\": [ {_ownRule} ] }}"))
        {
            var before = ReadAt(fixture.SettingsPath);
            var sameAgain = ReadAt(fixture.SettingsPath);

            fixture.Write(_shared, _sharedFile.Replace("\"braces\":false", "\"braces\":true", StringComparison.Ordinal));
            var sharedChanged = ReadAt(fixture.SettingsPath);

            fixture.Write("commitfence.json", $"{{ \"extends\": [\"{_shared}\"], \"rules\": [ {_ownRule.Replace("\"atMost\":40", "\"atMost\":20", StringComparison.Ordinal)} ] }}");
            var ownChanged = ReadAt(fixture.SettingsPath);

            Assert.True(before.HasSameRulesAs(sameAgain));
            Assert.False(before.HasSameRulesAs(sharedChanged));
            Assert.False(sharedChanged.HasSameRulesAs(ownChanged));
        }
    }

    private static RulesFixture Repository(string settingsText)
    {
        var fixture = new RulesFixture(settingsText);

        fixture.Write(_shared, _sharedFile);
        return fixture;
    }

    private static RuleSettings ReadAt(string settingsPath)
    {
        var languages = new List<ILanguage> { new CSharpLanguage(new FakeDotnet(TestPaths.Temp), new SystemFileSystem(), new TestDataFolder(TestPaths.Temp)) };

        return new SettingsFile(new SystemFileSystem(), new SettingsReader(languages)).Read(settingsPath);
    }

    private static string RepositoryFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while(folder != null && !File.Exists(Path.Combine(folder.FullName, "CF.slnx")))
            folder = folder.Parent;

        return folder?.FullName ?? throw new InvalidOperationException("The repository's folder was not found above the tests.");
    }
}