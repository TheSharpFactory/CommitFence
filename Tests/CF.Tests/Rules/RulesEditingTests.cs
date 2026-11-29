using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using CF.Adapters.Storage;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// The commands that change the rules of a team: a change reaches the next review, nothing unrelated is lost, and a change
/// that cannot be made leaves the file as it was.
/// </summary>
public sealed class RulesEditingTests
{
    private static string Three { get; } = """
        namespace Sample;

        public class Three
        {
            public int Run(int value)
            {
                if(value > 0) { return 1; }

                if(value < 0)
                    return -1;

                if(value == 0)
                {
                    value = 1;
                    return value;
                }

                return 0;
            }
        }

        """;

    private static string Methods { get; } = """
        public class Keys : KeysBase
        {
            protected override void OnKeyDown(int key)
            {
            }

            protected void Helper()
            {
            }
        }

        """;

    private static string UntidySettings { get; } = /*lang=json,strict*/ "{\"structure\":{\"directions\":{\"forbid\":[\"alpha -> beta\"],\"allow\":[\"beta -> alpha\"]},\"modules\":{\"alpha\":[\"namespace:Alpha\"],\"beta\":[\"namespace:Beta\",\"folder:src/beta/**\"]}},\r\n\"rules\":[{\"for\":\"if-statement\",\"id\":\"TEAM010\",\"language\":\"csharp\",\"severity\":\"block\",\"title\":\"No braces\",\"where\":{\"statementsInBody\":1},\"require\":{\"braces\":false}},\r\n{\"id\":\"TEAM011\",\"language\":\"csharp\",\"for\":\"method\",\"severity\":\"block\",\"title\":\"Tidy > ünïcode\",\"where\":{\"isOverride\":false},\"require\":{\"writtenAccess\":[\"public\",\"private\"]},\"paths\":[\"src/**\"],\"why\":\"because\"}],\r\n\"requires\":\"1.0.0.0\"}\r\n";

    private static readonly string[] _onlyTeam010 = new string[] { "TEAM010" };
    private static readonly string[] _settingsFiles = new string[] { "commitfence.json" };
    private static readonly string[] _settingsAndTempFiles = new string[] { "commitfence.json", "commitfence.json.new" };
    private static readonly string[] _insertedAndCopiedIds = new string[] { "odd id", "TEAM020", "TEAM011", "TEAM014" };

    private static readonly InvalidEditCase[] _invalidEditCases = new InvalidEditCase[]
    {
        new InvalidEditCase { Name = "disable a rule that is not there", Command = "rules|disable|NOPE", MustSay = "NOPE" },
        new InvalidEditCase { Name = "a value of the wrong type", Command = "rules|add|X1|--for|if-statement|--title|t|--require|braces=banana", MustSay = "true or false" },
        new InvalidEditCase { Name = "an id that is taken", Command = "rules|add|TEAM010|--for|if-statement|--title|t|--require|braces=true", MustSay = "already used" },
        new InvalidEditCase { Name = "a type that breaks a condition of the rule", Command = "rules|set|TEAM010|--for|method", MustSay = "statementsInBody" },
        new InvalidEditCase { Name = "a copy under an id that is not an id", Command = "rules|copy|TEAM010|bad id", MustSay = "is not a rule id" }
    };

    /// <summary>
    /// Invalid rule editing case names.
    /// </summary>
    /// <returns>The test case names.</returns>
    public static TheoryData<string> InvalidEdits()
    {
        var names = new TheoryData<string>();

        foreach(var item in _invalidEditCases)
        {
            names.Add(item.Name);
        }

        return names;
    }

    private static InvalidEditCase FindInvalidEditCase(string caseName)
    {
        foreach(var item in _invalidEditCases)
        {
            if(string.CompareOrdinal(item.Name, caseName) == 0)
                return item;
        }

        throw new InvalidOperationException("Unknown invalid edit case: " + caseName);
    }

    private static int LineOf(string text, string marker)
    {
        var remaining = text.AsSpan();
        var markerSpan = marker.AsSpan();
        var line = 1;

        while(true)
        {
            var end = remaining.IndexOf('\n');
            var current = end < 0 ? remaining : remaining.Slice(0, end);

            if(current.Contains(markerSpan, StringComparison.Ordinal))
                return line;

            if(end < 0)
                return 0;

            remaining = remaining.Slice(end + 1);
            line++;
        }
    }

    private static CommandResult Review(RulesFixture fixture, params string[] files)
    {
        var arguments = new List<string>(files.Length + 4);

        arguments.Add("review");
        arguments.Add("--files");
        arguments.AddRange(files);
        arguments.Add("--settings");
        arguments.Add("commitfence.json");

        return fixture.Commands.Run(arguments.ToArray());
    }

    private static List<string> Describe(IEnumerable<RuleCondition> conditions)
    {
        var items = new List<string>();

        foreach(var condition in conditions)
        {
            items.Add(condition.PropertyName + "=" + string.Join(",", condition.ExpectedValues));
        }

        return items;
    }

    /// <summary>
    /// Adding, modifying, changing severity, disabling, enabling, and removing rules affect subsequent reviews as expected.
    /// </summary>
    [Fact]
    public void SavedEditsChangeTheNextReview()
    {
        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule))
        {
            fixture.Write("Three.cs", Three);
            fixture.Write("Methods.cs", Methods);
            var commands = fixture.Commands;
            var helper = LineOf(Methods, "Helper");
            var keyDown = LineOf(Methods, "OnKeyDown");

            var original = Review(fixture, "Three.cs");

            Assert.Equal(ExitCode.Blocked, original.ExitCode);
            Assert.Contains($"Three.cs({LineOf(Three, "value > 0")},9): error TEAM010", original.Output, StringComparison.Ordinal);
            Assert.DoesNotContain($"Three.cs({LineOf(Three, "value < 0")},", original.Output, StringComparison.Ordinal);

            // a new rule: its filter and requirement are shown back, and the next review applies it to the method that breaks it
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "add", "TEAM016", "--for", "method", "--title", "Public methods only", "--where", "isOverride=false", "--require", "writtenAccess=public", "--why", "Keep the surface small").ExitCode);
            var shown = commands.Run("rules", "show", "TEAM016").Output;

            Assert.Contains("isOverride", shown, StringComparison.Ordinal);
            Assert.Contains("writtenAccess", shown, StringComparison.Ordinal);
            Assert.Contains("Keep the surface small", shown, StringComparison.Ordinal);
            var added = Review(fixture, "Methods.cs");

            Assert.Equal(ExitCode.Blocked, added.ExitCode);
            Assert.Contains($"Methods.cs({helper},", added.Output, StringComparison.Ordinal);
            Assert.DoesNotContain($"Methods.cs({keyDown},", added.Output, StringComparison.Ordinal);

            // the filter changes and the finding moves to the other method
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "set", "TEAM016", "--where", "isOverride=true").ExitCode);
            var moved = Review(fixture, "Methods.cs");

            Assert.Contains($"Methods.cs({keyDown},", moved.Output, StringComparison.Ordinal);
            Assert.DoesNotContain($"Methods.cs({helper},", moved.Output, StringComparison.Ordinal);

            // a warning does not stop the push
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "severity", "TEAM016", "warn").ExitCode);
            var warned = Review(fixture, "Methods.cs");

            Assert.Equal(ExitCode.Passed, warned.ExitCode);
            Assert.Contains("warning TEAM016", warned.Output, StringComparison.Ordinal);

            // off: nothing is found, the listings say it is off, and a rule that needs a build still leaves the review incomplete
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "disable", "TEAM016").ExitCode);
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "add", "TEAM017", "--for", "usage", "--title", "No clock", "--where", "target=System.DateTime.Now", "--forbid").ExitCode);
            Assert.True(HasLineWithBoth(commands.Run("rules", "list").Output, "TEAM016", "(off)"));
            Assert.Contains("off", commands.Run("rules", "show", "TEAM016").Output, StringComparison.Ordinal);
            var disabled = Review(fixture, "Methods.cs");

            Assert.Equal(ExitCode.Incomplete, disabled.ExitCode);
            Assert.DoesNotContain("TEAM016", disabled.Output, StringComparison.Ordinal);
            Assert.Contains("not run: TEAM017", disabled.Output, StringComparison.Ordinal);

            Assert.Equal(ExitCode.Passed, commands.Run("rules", "enable", "TEAM016").ExitCode);
            Assert.Contains("warning TEAM016", Review(fixture, "Methods.cs").Output, StringComparison.Ordinal);

            // removed, the rules are the original ones again and a review applies only them
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "remove", "TEAM016").ExitCode);
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "remove", "TEAM017").ExitCode);
            Assert.Equal(_onlyTeam010, fixture.RuleIds());
            var removed = Review(fixture, "Methods.cs");

            Assert.Equal(ExitCode.Passed, removed.ExitCode);
            Assert.DoesNotContain("TEAM016", removed.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Editing a rule preserves unrelated settings, line endings, Unicode text, and neighbouring files.
    /// </summary>
    [Fact]
    public void EditingPreservesUnrelatedSettingsAndNeighbourFiles()
    {
        using(var fixture = new RulesFixture(UntidySettings))
        {
            fixture.Write("commitfence.json.new", "KEEP");
            var before = fixture.Settings();

            var result = fixture.Commands.Run("rules", "severity", "TEAM011", "warn");

            // everything but the one value is what it was: the requirement, the other rule, the modules and both lists of directions
            Assert.Equal(ExitCode.Passed, result.ExitCode);

            var updatedRules = new List<RuleDefinition>(before.Rules.Count);

            foreach(var rule in before.Rules)
            {
                if(string.CompareOrdinal(rule.Id, "TEAM011") == 0)
                {
                    updatedRules.Add(rule.WithSeverity(Severity.Warn));
                }
                else
                {
                    updatedRules.Add(rule);
                }
            }

            var expected = new RuleSettings(updatedRules)
            {
                Requires = before.Requires,
                Structure = before.Structure
            };

            Assert.Equal(new SettingsWriter("\n").Write(expected), new SettingsWriter("\n").Write(fixture.Settings()));
            Assert.Equal("Tidy > ünïcode", fixture.Settings().FindRule("TEAM011").Title);

            // the file keeps its line ends, and nothing was left or touched beside it
            var text = fixture.SettingsText();

            Assert.Contains("\r\n", text, StringComparison.Ordinal);
            Assert.DoesNotContain("\n", text.Replace("\r\n", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
            Assert.Equal("KEEP", File.ReadAllText(Path.Combine(fixture.Folder, "commitfence.json.new"), Encoding.UTF8));
            Assert.Equal(_settingsAndTempFiles, fixture.FilesBesideSettings());
        }
    }

    /// <summary>
    /// Concurrent rule edits serialize through the settings lock and keep both updates.
    /// </summary>
    [Fact]
    public async Task ConcurrentEditorsRetainBothSuccessfulChanges()
    {
        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule, RulesFixture.MethodRule))
        {
            // two programs with their own services, one data folder and the product's own lock: the first holds the lock when the second asks
            var realLock = new FileSettingsLock(fixture.Commands.DataFolder);
            var first = new GatedLock(realLock, true);
            var second = new GatedLock(realLock, false);
            var firstCommands = new CommandHarness(fixture.Folder, null, first);
            var secondCommands = new CommandHarness(fixture.Folder, null, second);
            var disableWork = new CommandWork(firstCommands, "rules", "disable", "TEAM010");
            var severityWork = new CommandWork(secondCommands, "rules", "severity", "TEAM011", "warn");

            var disabling = Task.Run(disableWork.Run, TestContext.Current.CancellationToken);

            Assert.True(first.Held.Wait(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken));
            var warning = Task.Run(severityWork.Run, TestContext.Current.CancellationToken);

            Assert.True(second.Requested.Wait(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken));
            first.Release.Set();

            Assert.Equal(ExitCode.Passed, (await disabling).ExitCode);
            Assert.Equal(ExitCode.Passed, (await warning).ExitCode);
            var settings = fixture.Settings();

            Assert.False(settings.FindRule("TEAM010").Enabled);
            Assert.Equal(Severity.Warn, settings.FindRule("TEAM011").Severity);
        }
    }

    /// <summary>
    /// Invalid rule edits fail without altering the settings file or leaving temporary files.
    /// </summary>
    /// <param name="caseName">The name of the invalid edit case to run.</param>
    [Theory]
    [MemberData(nameof(InvalidEdits))]
    public void InvalidEditLeavesSettingsIntact(string caseName)
    {
        var testCase = FindInvalidEditCase(caseName);

        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule, RulesFixture.MethodRule))
        {
            var before = fixture.SettingsBytes();
            var result = fixture.Commands.Run(SplitBy(testCase.Command, '|').ToArray());

            Assert.Equal(ExitCode.BadSettingsOrUsage, result.ExitCode);
            Assert.Equal(string.Empty, result.Output);
            Assert.Contains(testCase.MustSay, result.Error, StringComparison.Ordinal);
            Assert.Equal(before, fixture.SettingsBytes());
            Assert.Equal(_settingsFiles, fixture.FilesBesideSettings());
        }
    }

    /// <summary>
    /// Inserting a rule before another and copying a rule preserve order and rule properties.
    /// </summary>
    [Fact]
    public void InsertAndCopyPreserveRuleOrderAndContents()
    {
        var legacy = RulesFixture.BracedIfRule.Replace("TEAM010", "odd id", StringComparison.Ordinal);

        using(var fixture = RulesFixture.Canonical(legacy, RulesFixture.MethodRule))
        {
            var commands = fixture.Commands;

            Assert.Equal(ExitCode.Passed, commands.Run("rules", "add", "TEAM020", "--for", "if-statement", "--title", "Inserted", "--require", "braces=true", "--before", "TEAM011").ExitCode);
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "disable", "TEAM011").ExitCode);
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "copy", "TEAM011", "TEAM014").ExitCode);

            // the id with a space is still listed, the new rule sits where it was asked, the copy right after its original
            Assert.Equal(_insertedAndCopiedIds, fixture.RuleIds());
            var original = fixture.Settings().FindRule("TEAM011");
            var copy = fixture.Settings().FindRule("TEAM014");

            Assert.Equal("Copy of " + original.Title, copy.Title);
            Assert.False(copy.Enabled);
            Assert.Equal(original.ArtifactType, copy.ArtifactType);
            Assert.Equal(original.Severity, copy.Severity);
            Assert.Equal(Describe(original.Where), Describe(copy.Where));
            Assert.Equal(Describe(original.Require), Describe(copy.Require));
            Assert.Equal(ExitCode.Passed, commands.Run("rules", "list").ExitCode);
        }
    }

    private static bool HasLineWithBoth(string text, string first, string second)
    {
        var remaining = text.AsSpan();
        var firstSpan = first.AsSpan();
        var secondSpan = second.AsSpan();

        while(true)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining.Slice(0, end);

            if(line.Contains(firstSpan, StringComparison.Ordinal) && line.Contains(secondSpan, StringComparison.Ordinal))
                return true;

            if(end < 0)
                return false;

            remaining = remaining.Slice(end + 1);
        }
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
}