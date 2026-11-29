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
/// One shared rule file for many repositories: what the repository file's extends merges in, what a save writes back, and
/// what may and may not be changed from the repository.
/// </summary>
public sealed class SharedRulesTests
{
    private static string Shared { get; } = "shared.json";
    private static string OwnRule { get; } = /*lang=json,strict*/ "{\"id\":\"OWN1\",\"language\":\"csharp\",\"for\":\"method\",\"severity\":\"warn\",\"title\":\"Own rule\",\"require\":{\"lines\":{\"atMost\":40}}}";
    private static string VisibleSource { get; } = "namespace Sample;\n\npublic class Visible\n{\n    public int Run(int v)\n    {\n        if(v > 0) { return 1; }\n\n        return 0;\n    }\n}\n";
    private static string SharedFile { get; } = "{ \"rules\": [ " + RulesFixture.BracedIfRule + ", " + RulesFixture.MethodRule + ", " + RulesFixture.ClockRule + " ] }\n";

    private static readonly string[] _mergedRuleIds = new string[] { "TEAM010", "TEAM011", "TEAM012", "OWN1" };
    private static readonly string[] _mergedActiveRuleIds = new string[] { "TEAM010", "TEAM012", "OWN1" };
    private static readonly string[] _sharedIds = new string[] { Shared };
    private static readonly string[] _ownRuleIds = new string[] { "OWN1" };
    private static readonly string[] _enabledAfterDisableIds = new string[] { "TEAM011", "TEAM012" };
    private static readonly string[] _copiedRuleIds = new string[] { "TEAM010", "TEAM011", "TEAM012", "OWN2" };
    private static readonly string[][] _refusedSharedCommands = new string[][]
    {
        new string[] { "rules", "severity", "TEAM010", "warn" },
        new string[] { "rules", "set", "TEAM010", "--title", "x" },
        new string[] { "rules", "remove", "TEAM010" }
    };

    /// <summary>
    /// Shared rules precede the repository's own rules, switches apply to shared rules, and unknown switches report notes.
    /// </summary>
    [Fact]
    public void TheRulesInEffectAreTheSharedOnesThenTheRepositorysOwn()
    {
        var replacement = RulesFixture.ClockRule.Replace("Use IClock, not DateTime.Now", "Our own words about the clock", StringComparison.Ordinal);

        using(var fixture = Repository($"{{ \"extends\": [\"{Shared}\"], \"rules\": [ {{ \"id\": \"TEAM011\", \"enabled\": false }}, {replacement}, {OwnRule}, {{ \"id\": \"DROPPED\", \"enabled\": false }} ] }}"))
        {
            var settings = ReadAt(fixture.SettingsPath);

            Assert.Equal(_mergedRuleIds, RuleIds(settings.Rules));
            Assert.Equal(Shared, settings.FindRule("TEAM010").SharedFrom);
            Assert.Equal(_mergedActiveRuleIds, RuleIds(settings.ActiveRules));
            Assert.False(settings.FindRule("TEAM011").Enabled);
            Assert.Equal(Shared, settings.FindRule("TEAM011").SharedFrom);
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

    /// <summary>
    /// Adding a repository rule preserves <c>extends</c>, writes only the repository's own rules, and raises <c>requires</c>.
    /// </summary>
    [Fact]
    public void SavingAfterAddingARuleWritesOnlyTheRepositorysOwnEntries()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{Shared}\"], \"rules\": [] }}"))
        {
            var added = fixture.Commands.Run("rules", "add", "OWN1", "--for", "method", "--title", "Own rule", "--require", "lines=40");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            using(var saved = JsonDocument.Parse(fixture.SettingsText()))
            {
                Assert.Equal(_sharedIds, ArrayTexts(saved.RootElement.GetProperty("extends")));
                Assert.Equal(_ownRuleIds, ArrayPropertyTexts(saved.RootElement.GetProperty("rules"), "id"));
                Assert.Equal("1.0.0.8", saved.RootElement.GetProperty("requires").GetString());
                Assert.Equal(_mergedRuleIds, RuleIds(ReadAt(fixture.SettingsPath).Rules));
            }
        }
    }

    /// <summary>
    /// Shared rules can be toggled or copied locally, while edits to their definition are refused with a clear message.
    /// </summary>
    [Fact]
    public void ASharedRuleIsSwitchedFromTheRepositoryButChangedOnlyInItsFile()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{Shared}\"], \"rules\": [] }}"))
        {
            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("rules", "disable", "TEAM010").ExitCode);

            Assert.Contains(/*lang=json,strict*/ "{ \"id\": \"TEAM010\", \"enabled\": false }", fixture.SettingsText(), StringComparison.Ordinal);
            Assert.False(ReadAt(fixture.SettingsPath).FindRule("TEAM010").Enabled);
            Assert.Equal(_enabledAfterDisableIds, RuleIds(ReadAt(fixture.SettingsPath).ActiveRules));

            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("rules", "enable", "TEAM010").ExitCode);

            Assert.Empty(ReadAt(fixture.SettingsPath).Entries);
            var before = fixture.SettingsBytes();

            foreach(var command in _refusedSharedCommands)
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
            Assert.Equal(Shared, settings.FindRule("TEAM010").SharedFrom);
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

    /// <summary>
    /// Shared rule files containing non-rule sections such as <c>structure</c>, <c>strictness</c>, or <c>extends</c> are rejected.
    /// </summary>
    /// <param name="sharedText">The invalid shared rule file JSON content.</param>
    /// <param name="key">The disallowed top-level key expected in the error message.</param>
    [Theory]
    [InlineData(/*lang=json,strict*/ "{ \"structure\": { \"modules\": {} }, \"rules\": [] }", "structure")]
    [InlineData(/*lang=json,strict*/ "{ \"strictness\": \"strict\", \"rules\": [] }", "strictness")]
    [InlineData(/*lang=json,strict*/ "{ \"extends\": [\"other.json\"], \"rules\": [] }", "extends")]
    public void ASharedFileHoldsRulesOnlyAndIsRefusedWithItsPath(string sharedText, string key)
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{Shared}\"], \"rules\": [] }}"))
        {
            fixture.Write(Shared, sharedText);

            var exception = ExpectSettingsException(fixture.SettingsPath);

            Assert.Contains(Path.Combine(fixture.Folder, Shared), exception.Message, StringComparison.Ordinal);
            Assert.Contains(key, exception.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Duplicate rule identifiers across two shared files fail and report both file paths.
    /// </summary>
    [Fact]
    public void ARuleIdInTwoSharedFilesNamesBothFiles()
    {
        using(var fixture = Repository(/*lang=json,strict*/ "{ \"extends\": [\"shared.json\", \"more.json\"], \"rules\": [] }"))
        {
            fixture.Write("more.json", "{ \"rules\": [ " + RulesFixture.ClockRule + " ] }");

            var exception = ExpectSettingsException(fixture.SettingsPath);

            Assert.Contains("TEAM012", exception.Message, StringComparison.Ordinal);
            Assert.Contains(Path.Combine(fixture.Folder, Shared), exception.Message, StringComparison.Ordinal);
            Assert.Contains(Path.Combine(fixture.Folder, "more.json"), exception.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Malformed paths in <c>extends</c> fail with a clear invalid-path error across readers and commands.
    /// </summary>
    [Fact]
    public void ASharedPathThatCannotBeAPathFailsLikeAMissingFile()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ "{ \"extends\": [\"bad\\u0000name.json\"], \"rules\": [] }"))
        {
            fixture.Write("src/Visible.cs", VisibleSource);

            var exception = ExpectSettingsException(fixture.SettingsPath);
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

    /// <summary>
    /// Named-files review prints shared file paths once and orphan switches before findings.
    /// </summary>
    [Fact]
    public void ANamedFilesReviewSaysTheSharedFilesAndTheOrphanSwitchBeforeAnyFinding()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{Shared}\"], \"rules\": [ {{ \"id\": \"DROPPED\", \"enabled\": false }} ] }}"))
        {
            fixture.Write("src/Visible.cs", VisibleSource);

            var review = fixture.Commands.Run("review", "--files", "src/Visible.cs");

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            var lines = SplitNonEmptyLines(review.Output);

            Assert.Contains("Shared rules read from " + Path.Combine(fixture.Folder, Shared), lines[0], StringComparison.Ordinal);
            Assert.Contains("DROPPED", lines[1], StringComparison.Ordinal);
            Assert.Contains("TEAM010", lines[2], StringComparison.Ordinal);
            Assert.Equal(1, CountOccurrences(review.Output, "Shared rules read from"));
        }
    }

    /// <summary>
    /// Copying a shared rule onto its own identifier gives the shared-rule error, while copying to a new identifier succeeds.
    /// </summary>
    [Fact]
    public void CopyingASharedRuleOntoItsOwnIdGivesTheSharedRuleMessageAndACopyToANewIdIsAllowed()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{Shared}\"], \"rules\": [] }}"))
        {
            var onto = fixture.Commands.Run("rules", "copy", "TEAM010", "TEAM010");
            var ontoLowerCase = fixture.Commands.Run("rules", "copy", "TEAM010", "team010");
            var fresh = fixture.Commands.Run("rules", "copy", "TEAM010", "OWN2");

            Assert.NotEqual(ExitCode.Passed, onto.ExitCode);
            Assert.Contains($"TEAM010 comes from {Shared}; change it there, or copy it to a rule of your own.", onto.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("already used", onto.Error, StringComparison.Ordinal);
            Assert.Contains($"TEAM010 comes from {Shared}; change it there", ontoLowerCase.Error, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Passed, fresh.ExitCode);
            Assert.Equal(_copiedRuleIds, RuleIds(ReadAt(fixture.SettingsPath).Rules));
        }
    }

    /// <summary>
    /// <c>HasSameRulesAs</c> detects changes in rule contents across both shared and repository-local rules.
    /// </summary>
    [Fact]
    public void TheReadBackCheckComparesRuleContentsNotOnlyIds()
    {
        using(var fixture = Repository($"{{ \"extends\": [\"{Shared}\"], \"rules\": [ {OwnRule} ] }}"))
        {
            var before = ReadAt(fixture.SettingsPath);
            var sameAgain = ReadAt(fixture.SettingsPath);

            fixture.Write(Shared, SharedFile.Replace("\"braces\":false", "\"braces\":true", StringComparison.Ordinal));
            var sharedChanged = ReadAt(fixture.SettingsPath);

            fixture.Write("commitfence.json", $"{{ \"extends\": [\"{Shared}\"], \"rules\": [ {OwnRule.Replace("\"atMost\":40", "\"atMost\":20", StringComparison.Ordinal)} ] }}");
            var ownChanged = ReadAt(fixture.SettingsPath);

            Assert.True(before.HasSameRulesAs(sameAgain));
            Assert.False(before.HasSameRulesAs(sharedChanged));
            Assert.False(sharedChanged.HasSameRulesAs(ownChanged));
        }
    }

    private static RulesFixture Repository(string settingsText)
    {
        var fixture = new RulesFixture(settingsText);

        fixture.Write(Shared, SharedFile);
        return fixture;
    }

    private static RuleSettings ReadAt(string settingsPath)
    {
        var languages = new List<ILanguage> { new CSharpLanguage(new FakeDotnet(TestPaths.Temp), new SystemFileSystem(), new TestDataFolder(TestPaths.Temp)) };

        return new SettingsFile(new SystemFileSystem(), new SettingsReader(languages)).Read(settingsPath);
    }

    private static SettingsException ExpectSettingsException(string settingsPath)
    {
        var thrown = (SettingsException)null;

        try
        {
            ReadAt(settingsPath);
        }
        catch(SettingsException exception)
        {
            thrown = exception;
        }

        Assert.NotNull(thrown);
        return thrown;
    }

    private static List<string> RuleIds(IReadOnlyList<RuleDefinition> rules)
    {
        var ids = new List<string>(rules.Count);

        foreach(var rule in rules)
        {
            ids.Add(rule.Id);
        }

        return ids;
    }

    private static List<string> ArrayTexts(JsonElement array)
    {
        var values = new List<string>();

        foreach(var item in array.EnumerateArray())
        {
            values.Add(item.GetString());
        }

        return values;
    }

    private static List<string> ArrayPropertyTexts(JsonElement array, string propertyName)
    {
        var values = new List<string>();

        foreach(var item in array.EnumerateArray())
        {
            values.Add(item.GetProperty(propertyName).GetString());
        }

        return values;
    }

    private static List<string> SplitNonEmptyLines(string text)
    {
        var lines = new List<string>();
        var remaining = text.AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining.Slice(0, end);
            var trimmed = line.TrimEnd('\r');

            if(trimmed.Length > 0)
                lines.Add(trimmed.ToString());

            if(end < 0)
                return lines;

            remaining = remaining.Slice(end + 1);
        }

        return lines;
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var remaining = text.AsSpan();
        var target = value.AsSpan();

        while(true)
        {
            var index = remaining.IndexOf(target, StringComparison.Ordinal);

            if(index < 0)
                return count;

            count++;
            remaining = remaining.Slice(index + target.Length);
        }
    }

    private static string RepositoryFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while(folder != null && !File.Exists(Path.Combine(folder.FullName, "CF.slnx")))
        {
            folder = folder.Parent;
        }

        if(folder == null)
            throw new InvalidOperationException("The repository's folder was not found above the tests.");

        return folder.FullName;
    }
}