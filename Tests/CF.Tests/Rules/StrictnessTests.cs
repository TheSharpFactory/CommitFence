using System;
using System.IO;
using System.Text;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Tests.Review.Support;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Strictness settings, the shared mapping, and settings changes through the command line.</summary>
public sealed class StrictnessTests
{
    private static string Custom { get; } = /*lang=json,strict*/ """{"error":"off","warning":"block","suggestion":"warn"}""";
    private static string Structure { get; } = """
        "structure": { "modules": { "app": ["folder:App"], "core": ["folder:Core"] },
                       "directions": { "allow": ["app -> core"] } }
        """;

    private static readonly StrictnessReadCase[] _strictnessReadCases = new StrictnessReadCase[]
    {
        new StrictnessReadCase { Name = "omitted strictness defaults to standard", Text = "{}", ExpectedPreset = StrictnessPreset.Standard, ExpectedMessage = null, Line = 0, Column = 0 },
        new StrictnessReadCase { Name = "quiet preset", Text = /*lang=json,strict*/ "{\"strictness\":\"quiet\"}", ExpectedPreset = StrictnessPreset.Quiet, ExpectedMessage = null, Line = 0, Column = 0 },
        new StrictnessReadCase { Name = "standard preset", Text = /*lang=json,strict*/ "{\"strictness\":\"standard\"}", ExpectedPreset = StrictnessPreset.Standard, ExpectedMessage = null, Line = 0, Column = 0 },
        new StrictnessReadCase { Name = "strict preset", Text = /*lang=json,strict*/ "{\"strictness\":\"strict\"}", ExpectedPreset = StrictnessPreset.Strict, ExpectedMessage = null, Line = 0, Column = 0 },
        new StrictnessReadCase { Name = "custom mapping", Text = "{\"strictness\":" + Custom + "}", ExpectedPreset = StrictnessPreset.Custom, ExpectedMessage = null, Line = 0, Column = 0 },
        new StrictnessReadCase { Name = "unknown preset word", Text = /*lang=json,strict*/ "{\n  \"strictness\": \"loud\"\n}", ExpectedPreset = null, ExpectedMessage = "Strictness must be", Line = 2, Column = 3 },
        new StrictnessReadCase { Name = "missing warning key", Text = /*lang=json,strict*/ "{\n  \"strictness\": {\"error\":\"block\"}\n}", ExpectedPreset = null, ExpectedMessage = "needs a value for 'warning'", Line = 2, Column = 3 },
        new StrictnessReadCase { Name = "unknown mapping key", Text = /*lang=json,strict*/ "{\n  \"strictness\": {\n    \"note\":\"warn\"\n  }\n}", ExpectedPreset = null, ExpectedMessage = "key 'note' is not known", Line = 3, Column = 5 },
        new StrictnessReadCase { Name = "non-string effect value", Text = /*lang=json,strict*/ "{\n  \"strictness\": {\n    \"error\":true\n  }\n}", ExpectedPreset = null, ExpectedMessage = "effect of 'error' must be", Line = 3, Column = 5 }
    };

    /// <summary>
    /// The strictness reading case names checked by <see cref="StrictnessIsReadStrictly"/>.
    /// </summary>
    public static TheoryData<string> StrictnessReadCaseNames { get; } = CreateStrictnessReadCaseNames();

    /// <summary>
    /// Preset and custom strictness mappings map each severity word to its configured push effect.
    /// </summary>
    /// <param name="preset">The strictness preset under test.</param>
    /// <param name="error">The expected effect for <c>error</c>.</param>
    /// <param name="warning">The expected effect for <c>warning</c>.</param>
    /// <param name="suggestion">The expected effect for <c>suggestion</c>.</param>
    [Theory]
    [InlineData(StrictnessPreset.Quiet, Severity.Block, Severity.Warn, null)]
    [InlineData(StrictnessPreset.Standard, Severity.Block, Severity.Warn, Severity.Warn)]
    [InlineData(StrictnessPreset.Strict, Severity.Block, Severity.Block, Severity.Warn)]
    [InlineData(StrictnessPreset.Custom, null, Severity.Block, Severity.Warn)]
    public void SeverityWordsHaveThePresetOrCustomEffect(StrictnessPreset preset, Severity? error, Severity? warning, Severity? suggestion)
    {
        var mapping = preset == StrictnessPreset.Custom ? RulesFixture.Parse(Settings(Custom)).Strictness : Strictness.For(preset);

        Assert.Equal(error, mapping.EffectOf("error"));
        Assert.Equal(warning, mapping.EffectOf("warning"));
        Assert.Equal(suggestion, mapping.EffectOf("suggestion"));
        Assert.Null(mapping.EffectOf("silent"));
        Assert.Null(mapping.EffectOf("none"));
    }

    /// <summary>
    /// Valid strictness configurations parse to their presets and invalid ones fail with exact line and column positions.
    /// </summary>
    /// <param name="caseName">The name of the strictness reading case to run.</param>
    [Theory]
    [MemberData(nameof(StrictnessReadCaseNames))]
    public void StrictnessIsReadStrictly(string caseName)
    {
        var testCase = FindStrictnessReadCase(caseName);

        if(testCase.ExpectedPreset.HasValue)
        {
            Assert.Equal(testCase.ExpectedPreset.Value, RulesFixture.Parse(testCase.Text).Strictness.Preset);
            return;
        }

        var error = (SettingsException)null;

        try
        {
            RulesFixture.Parse(testCase.Text);
        }
        catch(SettingsException thrown)
        {
            error = thrown;
        }

        Assert.NotNull(error);
        Assert.Contains(testCase.ExpectedMessage, error.Message, StringComparison.Ordinal);
        Assert.Equal(testCase.Line, error.Line);
        Assert.Equal(testCase.Column, error.Column);
    }

    /// <summary>
    /// Editing rules preserves strictness and structure, and editing strictness preserves rules, structure, and requires.
    /// </summary>
    [Fact]
    public void EachEditorKeepsTheSettingsItDidNotChange()
    {
        var text = "{ \"requires\": \"1.0\", \"strictness\": " + Custom + ", \"rules\": [" + RulesFixture.BracedIfRule + "], " + Structure + " }";

        using(var fixture = new RulesFixture(text))
        {
            var before = fixture.Settings();

            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("rules", "set", "TEAM010", "--title", "Changed title").ExitCode);
            var afterRule = fixture.Settings();

            Assert.Equal(before.ConfiguredStrictness, afterRule.ConfiguredStrictness);
            Assert.Equal(before.Structure.Describe(), afterRule.Structure.Describe());

            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("settings", "set", "strictness", "strict").ExitCode);
            var afterSetting = fixture.Settings();

            Assert.Equal(StrictnessPreset.Strict, afterSetting.Strictness.Preset);
            Assert.Equal("Changed title", Assert.Single(afterSetting.Rules).Title);
            Assert.Equal(afterRule.Structure.Describe(), afterSetting.Structure.Describe());
            Assert.Equal(before.Requires, afterSetting.Requires);
        }
    }

    /// <summary>
    /// Custom strictness round-trips through settings saves and undo refuses when the file changed on disk.
    /// </summary>
    [Fact]
    public void OwnMappingReadsBackAndAChangedFileRefusesItsUndo()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"$schema":"https://example.org/schema.json","strictness":"quiet","rules":[]}"""))
        {
            var service = new SettingsService(new SystemFileSystem(), new FileSettingsLock(new TestDataFolder(fixture.Folder)), Array.Empty<Core.Code.ILanguage>());
            var standard = new StrictnessChoice(Strictness.Standard);

            service.ChangeStrictness(fixture.Folder, SetCustomPreset);

            Assert.Equal(new Strictness(StrictnessPreset.Custom, Severity.Block, Severity.Warn, null), fixture.Settings().Strictness);
            var edited = service.ChangeStrictness(fixture.Folder, ClearErrorEffect).After;

            Assert.Equal(edited, fixture.Settings().Strictness);
            var saved = fixture.SettingsText();

            Assert.StartsWith("""{"$schema":"https://example.org/schema.json",""", saved, StringComparison.Ordinal);
            Assert.Contains("\"strictness\":{ \"error\": \"off\"", saved, StringComparison.Ordinal);
            Assert.EndsWith(""","rules":[]}""", saved, StringComparison.Ordinal);

            var replacement = service.ChangeStrictness(fixture.Folder, standard.Apply);

            service.ChangeStrictness(fixture.Folder, new StrictnessChoice(replacement.Before).Apply, replacement.Revision);
            Assert.Equal(edited, fixture.Settings().Strictness);

            var second = service.ChangeStrictness(fixture.Folder, standard.Apply);
            var newer = fixture.SettingsText() + " ";

            fixture.Write(SettingsFileName.Default, newer);
            var refused = ExpectRuleChangeException(service, fixture.Folder, new StrictnessChoice(second.Before).Apply, second.Revision);

            Assert.Equal("Could not undo: commitfence.json changed on disk.", refused.Message);
            Assert.Equal(newer, fixture.SettingsText());
        }
    }

    /// <summary>
    /// Undo refuses to overwrite settings when a UTF-8 byte order mark was added on disk after saving.
    /// </summary>
    [Fact]
    public void UndoRefusesAByteOrderMarkAddedAfterSaving()
    {
        using(var fixture = new RulesFixture(Settings("\"quiet\"")))
        {
            var service = new SettingsService(new SystemFileSystem(), new FileSettingsLock(new TestDataFolder(fixture.Folder)), Array.Empty<Core.Code.ILanguage>());
            var saved = service.ChangeStrictness(fixture.Folder, new StrictnessChoice(Strictness.Standard).Apply);

            File.WriteAllText(fixture.SettingsPath, fixture.SettingsText(), Encoding.UTF8);
            var withMark = fixture.SettingsBytes();
            var refused = ExpectRuleChangeException(service, fixture.Folder, new StrictnessChoice(saved.Before).Apply, saved.Revision);

            Assert.Equal("Could not undo: commitfence.json changed on disk.", refused.Message);
            Assert.Equal(withMark, fixture.SettingsBytes());
        }
    }

    /// <summary>
    /// Saving strictness refuses when a UTF-8 byte order mark is added concurrently while the write is in flight.
    /// </summary>
    [Fact]
    public void StrictnessSaveRefusesAByteOrderMarkAddedWhileWorking()
    {
        var observer = new SettingsWriteObserver(false, null, true, false);
        var files = new ObservedFileSystem(SettingsWriteObserver.BeforeRead, observer.AfterRead);

        using(var fixture = new RulesFixture(Settings("\"quiet\""), fileSystem: files))
        {
            var service = new SettingsService(files, new FileSettingsLock(new TestDataFolder(fixture.Folder)), Array.Empty<Core.Code.ILanguage>());
            var refused = ExpectRuleChangeException(service, fixture.Folder, new StrictnessChoice(Strictness.Standard).Apply, null);

            Assert.Contains("changed while this command was working", refused.Message, StringComparison.Ordinal);
            Assert.NotNull(observer.LastWrittenBytes);
            Assert.Equal(observer.LastWrittenBytes, fixture.SettingsBytes());
        }
    }

    /// <summary>
    /// Settings CLI commands display active strictness counts and refuse stale or invalid settings files.
    /// </summary>
    [Fact]
    public void SettingsCommandsShowThePolicyAndRefuseStaleOrInvalidWrites()
    {
        var newer = Settings("\"quiet\"");
        var observer = new SettingsWriteObserver(false, newer, false, true);
        var files = new ObservedFileSystem(SettingsWriteObserver.BeforeRead, observer.AfterRead);

        using(var sdk = new FakeSdk())
        {
            using(var fixture = new RulesFixture(Settings(Custom), sdk.Runner(true), fileSystem: files))
            {
                fixture.Write("Program.cs", "class Program { }");
                fixture.Write(".editorconfig", "[*.cs]\ndotnet_diagnostic.CA1000.severity = warning\ndotnet_diagnostic.CA1001.severity = suggestion\ndotnet_diagnostic.CA1002.severity = error\n");

                var show = fixture.Commands.Run("settings", "show");

                Assert.Equal(ExitCode.Passed, show.ExitCode);
                Assert.Contains("Strictness: Custom", show.Output, StringComparison.Ordinal);
                Assert.Contains("Custom (in force)", show.Output, StringComparison.Ordinal);
                Assert.Contains("With Custom, 1 rules of the file block a push, 1 only warn and 1 are off.", show.Output, StringComparison.Ordinal);

                var stale = fixture.Commands.Run("settings", "set", "strictness", "strict");

                Assert.Equal(ExitCode.BadSettingsOrUsage, stale.ExitCode);
                Assert.Contains("changed while this command was working", stale.Error, StringComparison.Ordinal);
                Assert.Equal(newer, fixture.SettingsText());

                var set = fixture.Commands.Run("settings", "set", "strictness", "strict");

                Assert.Equal(ExitCode.Passed, set.ExitCode);
                Assert.Equal("Strictness set to Strict." + Environment.NewLine, set.Output);
                Assert.Equal(StrictnessPreset.Strict, fixture.Settings().Strictness.Preset);

                var invalid = Settings("\"loud\"");

                fixture.Write(SettingsFileName.Default, invalid);
                var refused = fixture.Commands.Run("settings", "set", "strictness", "strict");

                Assert.Equal(ExitCode.BadSettingsOrUsage, refused.ExitCode);
                Assert.Contains("Strictness must be", refused.Error, StringComparison.Ordinal);
                Assert.Equal(invalid, fixture.SettingsText());
            }
        }
    }

    private static TheoryData<string> CreateStrictnessReadCaseNames()
    {
        var names = new TheoryData<string>();

        foreach(var testCase in _strictnessReadCases)
        {
            names.Add(testCase.Name);
        }

        return names;
    }

    private static StrictnessReadCase FindStrictnessReadCase(string caseName)
    {
        foreach(var testCase in _strictnessReadCases)
        {
            if(string.CompareOrdinal(testCase.Name, caseName) == 0)
                return testCase;
        }

        throw new InvalidOperationException("Unknown strictness read case: " + caseName);
    }

    private static Strictness SetCustomPreset(Strictness current)
    {
        return current with { Preset = StrictnessPreset.Custom };
    }

    private static Strictness ClearErrorEffect(Strictness current)
    {
        return current with { Error = null };
    }

    private static RuleChangeException ExpectRuleChangeException(SettingsService service, string folder, Func<Strictness, Strictness> edit, string expectedRevision)
    {
        var thrown = (RuleChangeException)null;

        try
        {
            service.ChangeStrictness(folder, edit, expectedRevision);
        }
        catch(RuleChangeException exception)
        {
            thrown = exception;
        }

        Assert.NotNull(thrown);
        return thrown;
    }

    private static string Settings(string strictness)
    {
        return "{ \"strictness\": " + strictness + ", \"rules\": [] }";
    }
}