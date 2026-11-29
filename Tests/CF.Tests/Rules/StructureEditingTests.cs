using System;
using System.Collections.Generic;
using System.Text.Json;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Core.Code;
using CF.Core.Review;
using CF.Core.Services;
using CF.Core.Structure;
using CF.Tests.Review.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>How structure edits and the command line read, save and undo the settings.</summary>
public sealed class StructureEditingTests
{
    private static readonly string[] _preservedStructureKeys = new string[] { "references", "layout" };

    private static readonly StructureChangeCase[] _structureChangeCases = new StructureChangeCase[]
    {
        new StructureChangeCase { Name = "add module", Action = "add-module", ModuleName = "docs", Value = null, ExpectedNames = "web,core,store,docs", ExpectedParts = "", ExpectedDirections = "web -> core,core -> store" },
        new StructureChangeCase { Name = "rename module", Action = "rename-module", ModuleName = "web", Value = "http", ExpectedNames = "http,core,store", ExpectedParts = "folder:src/Web/**,project:Web", ExpectedDirections = "http -> core,core -> store" },
        new StructureChangeCase { Name = "remove module", Action = "remove-module", ModuleName = "web", Value = null, ExpectedNames = "core,store", ExpectedParts = "", ExpectedDirections = "core -> store" },
        new StructureChangeCase { Name = "add part", Action = "add-part", ModuleName = "web", Value = "namespace:Shop.Web", ExpectedNames = "web,core,store", ExpectedParts = "folder:src/Web/**,project:Web,namespace:Shop.Web", ExpectedDirections = "web -> core,core -> store" },
        new StructureChangeCase { Name = "remove part", Action = "remove-part", ModuleName = "web", Value = "folder:src/Web/**", ExpectedNames = "web,core,store", ExpectedParts = "project:Web", ExpectedDirections = "web -> core,core -> store" },
        new StructureChangeCase { Name = "allow direction", Action = "allow", ModuleName = "web", Value = "store", ExpectedNames = "web,core,store", ExpectedParts = "folder:src/Web/**,project:Web", ExpectedDirections = "web -> core,core -> store,web -> store" },
        new StructureChangeCase { Name = "stop allowing direction", Action = "stop-allowing", ModuleName = "web", Value = "core", ExpectedNames = "web,core,store", ExpectedParts = "folder:src/Web/**,project:Web", ExpectedDirections = "core -> store" }
    };

    private static readonly DirectionEditCase[] _directionEditCases = new DirectionEditCase[]
    {
        new DirectionEditCase { Name = "allow new direction in allow list", ListKey = "allow", AllowList = true, From = "web", To = "store", Permit = true, ExpectedCount = 3 },
        new DirectionEditCase { Name = "forbid existing direction in allow list", ListKey = "allow", AllowList = true, From = "web", To = "core", Permit = false, ExpectedCount = 1 },
        new DirectionEditCase { Name = "allow forbidden direction in forbid list", ListKey = "forbid", AllowList = false, From = "web", To = "core", Permit = true, ExpectedCount = 5 },
        new DirectionEditCase { Name = "forbid direction in forbid list", ListKey = "forbid", AllowList = false, From = "web", To = "store", Permit = false, ExpectedCount = 3 }
    };

    /// <summary>
    /// The structure change case names checked by <see cref="ChangesReadBackAndKeepUnrelatedSettings"/>.
    /// </summary>
    public static TheoryData<string> StructureChangeCaseNames { get; } = CreateStructureChangeCaseNames();

    /// <summary>
    /// The direction edit case names checked by <see cref="DirectionEditsAndReportsSpeakInPermissions"/>.
    /// </summary>
    public static TheoryData<string> DirectionEditCaseNames { get; } = CreateDirectionEditCaseNames();

    private static string Settings { get; } = /*lang=json,strict*/ """
        {
          "strictness": {"error":"block","warning":"warn","suggestion":"off"},
          "rules": [
            {
              "id":"TEAM010","language":"csharp","for":"if-statement","severity":"block","enabled":true,
              "title":"Braces","where":{"statementsInBody":1},"require":{"braces":false}
            }
          ],
          "structure": {
            "modules": {"web":["folder:src/Web/**","project:Web"],"core":["namespace:Shop.Core"],"store":["project:Store"]},
            "directions": {"allow":["web -> core","core -> store"],"noCycles":true},
            "references":[{"from":"project:Core","mustNotReference":["project:Web","package:Ui*"]}],
            "layout":[{"folder":"src/Web","filesNamed":"*Page.cs"},{"rule":"one-type-per-file","under":"src"}]
          }
        }
        """;

    /// <summary>
    /// Each structure edit applies cleanly, reads back accurately, preserves unrelated sections, and undoes to the original file.
    /// </summary>
    /// <param name="caseName">The name of the structure change case to run.</param>
    [Theory]
    [MemberData(nameof(StructureChangeCaseNames))]
    public void ChangesReadBackAndKeepUnrelatedSettings(string caseName)
    {
        var testCase = FindStructureChangeCase(caseName);

        using(var fixture = new RulesFixture(Settings))
        {
            var service = Service(fixture);
            var change = Apply(service, fixture.Folder, new StructureEditInput { Action = testCase.Action, Name = testCase.ModuleName, Value = testCase.Value });
            var settings = fixture.Settings();
            var targetName = string.CompareOrdinal(testCase.Action, "rename-module") == 0 ? testCase.Value : testCase.ModuleName;
            var edited = FindModule(settings.Structure.Modules, targetName);
            var selectors = edited == null ? Array.Empty<ModuleSelector>() : edited.Selectors;

            Assert.Equal(testCase.ExpectedNames, string.Join(",", ModuleNames(settings.Structure.Modules)));
            Assert.Equal(testCase.ExpectedParts, string.Join(",", selectors));
            Assert.Equal(testCase.ExpectedDirections, string.Join(",", settings.Structure.Directions.Allow));
            Assert.True(settings.Structure.Directions.NoCycles);
            AssertUnrelatedSettings(fixture.SettingsText());

            service.Undo(fixture.Folder, change);
            Assert.Equal(Settings, fixture.SettingsText());
        }
    }

    /// <summary>
    /// Renaming or removing a module updates all referencing directions and undo restores the prior text and order.
    /// </summary>
    /// <param name="list">The direction list key (<c>allow</c> or <c>forbid</c>).</param>
    /// <param name="allowed"><c>true</c> for an allow list; <c>false</c> for a forbid list.</param>
    [Theory]
    [InlineData("allow", true)]
    [InlineData("forbid", false)]
    public void ModuleChangesReachEveryDirectionAndUndoRestoresOrder(string list, bool allowed)
    {
        using(var fixture = new RulesFixture(Settings.Replace("\"allow\"", $"\"{list}\"", StringComparison.Ordinal)))
        {
            var service = Service(fixture);

            service.RenameModule(fixture.Folder, "core", "logic");

            var renamed = fixture.SettingsText();
            var directions = fixture.Settings().Structure.Directions;

            Assert.Equal("web -> logic,logic -> store", string.Join(",", allowed ? directions.Allow : directions.Forbid));
            Assert.Equal(allowed, directions.Permits("web", "logic"));
            Assert.Equal(allowed, directions.Permits("logic", "store"));

            var removed = service.RemoveModule(fixture.Folder, "logic");
            var after = service.Show(fixture.Folder);

            Assert.Equal("web,store", string.Join(",", ReportModuleNames(after.Modules)));
            Assert.Empty(allowed ? after.Directions.Allow : after.Directions.Forbid);
            Assert.Equal(allowed, after.Directions.Allow != null);
            Assert.Equal(!allowed, after.Directions.Forbid != null);
            Assert.Equal(!allowed, ContainsDirection(after.AllowedDirections, new StructureDirection("web", "store")));

            service.Undo(fixture.Folder, removed);
            Assert.Equal(renamed, fixture.SettingsText());
        }
    }

    /// <summary>
    /// Setting direction permissions updates both allow and forbid lists and reports effective module permissions accurately.
    /// </summary>
    /// <param name="caseName">The name of the direction edit case to run.</param>
    [Theory]
    [MemberData(nameof(DirectionEditCaseNames))]
    public void DirectionEditsAndReportsSpeakInPermissions(string caseName)
    {
        var testCase = FindDirectionEditCase(caseName);

        using(var fixture = new RulesFixture(Settings.Replace("\"allow\"", $"\"{testCase.ListKey}\"", StringComparison.Ordinal)))
        {
            var service = Service(fixture);

            service.SetDirection(fixture.Folder, testCase.From, testCase.To, testCase.Permit);

            var report = service.Show(fixture.Folder);

            Assert.Equal(testCase.ExpectedCount, report.AllowedDirections.Count);
            Assert.Equal(testCase.Permit, fixture.Settings().Structure.Directions.Permits(testCase.From, testCase.To));
            Assert.Equal(testCase.Permit, ContainsDirection(report.AllowedDirections, new StructureDirection(testCase.From, testCase.To)));
            Assert.Equal(testCase.Permit, ContainsText(FindModuleReport(report.Modules, testCase.From).MayUse, testCase.To));
            Assert.Equal(testCase.Permit, ContainsText(FindModuleReport(report.Modules, testCase.To).UsedBy, testCase.From));
            Assert.Equal(testCase.AllowList, report.Directions.Allow != null);
            AssertUnrelatedSettings(fixture.SettingsText());
        }
    }

    /// <summary>
    /// Invalid structure edits, write denials, and concurrent file changes fail without altering settings or leaving temp files.
    /// </summary>
    /// <param name="action">The structure CLI subcommand or simulated failure scenario.</param>
    /// <param name="name">The target module name.</param>
    /// <param name="value">The optional third argument, or <c>null</c>.</param>
    /// <param name="reason">The expected error message substring.</param>
    [Theory]
    [InlineData("add-module", "web", null, "already exists")]
    [InlineData("allow", "web", "missing", "'missing' is not a module")]
    [InlineData("add-part", "web", "package:Ui", "is not a kind of selector")]
    [InlineData("remove-part", "web", "project:Missing", "does not have the part")]
    [InlineData("deny-write", "docs", null, "could not be written")]
    [InlineData("stale-write", "docs", null, "changed while this command was working")]
    public void RefusalsLeaveTheFileAlone(string action, string name, string value, string reason)
    {
        var newer = /*lang=json,strict*/ "{\"rules\":[]}";
        var files = new ObservedFileSystem(QuietRead.Before, ReplacementReadFor(action, newer));

        using(var fixture = new RulesFixture(Settings, fileSystem: files))
        {
            var args = new List<string> { "structure", "set", action.EndsWith("-write", StringComparison.Ordinal) ? "add-module" : action, name };

            if(value != null)
                args.Add(value);

            var result = fixture.Commands.Run(args.ToArray());

            Assert.Equal(ExitCode.BadSettingsOrUsage, result.ExitCode);
            Assert.Contains(reason, result.Error, StringComparison.Ordinal);
            Assert.Equal(string.CompareOrdinal(action, "stale-write") == 0 ? newer : Settings, fixture.SettingsText());
            Assert.Equal("commitfence.json", Assert.Single(fixture.FilesBesideSettings()));
        }
    }

    /// <summary>
    /// Structure CLI commands update directions appropriately for explicit allow lists versus omitted direction lists.
    /// </summary>
    /// <param name="directions">The initial JSON directions property text.</param>
    /// <param name="confirmation">The expected confirmation message printed when allowing a direction.</param>
    [Theory]
    [InlineData("\"allow\":[]", "Allowed web to use core.")]
    [InlineData("", "Allowed web to use core. Every other use between modules is now a finding.")]
    public void CommandRunnerShowsTheFileAndWritesTwoDifferentChanges(string directions, string confirmation)
    {
        using(var fixture = new RulesFixture("{\"rules\":[],\"structure\":{\"modules\":{\"core\":[]},\"directions\":{" + directions + "}}}"))
        {
            var add = fixture.Commands.Run("structure", "set", "add-module", "web");
            var allow = fixture.Commands.Run("structure", "set", "allow", "web", "core");
            var show = fixture.Commands.Run("structure", "show");

            Assert.Equal(ExitCode.Passed, add.ExitCode);
            Assert.Equal(ExitCode.Passed, allow.ExitCode);
            Assert.Equal(ExitCode.Passed, show.ExitCode);
            Assert.Equal("Added module 'web'." + Environment.NewLine, add.Output);
            Assert.Equal(confirmation + Environment.NewLine, allow.Output);
            Assert.Equal(new List<string> { "Modules", "  core", "  web", "Allowed directions", "  web -> core", "2 modules, 1 allowed direction",
            "Not judged yet: no review has run" }, SplitNonEmptyLines(show.Output));
            Assert.Equal("web -> core", Assert.Single(fixture.Settings().Structure.Directions.Allow).ToString());
        }
    }

    /// <summary>
    /// Unrelated settings edits keep unjudged structure entries intact and file reviews report them as not run.
    /// </summary>
    [Fact]
    public void OtherSettingsEditsKeepUnjudgedStructureAndReviewsNameIt()
    {
        using(var fixture = new RulesFixture(Settings))
        {
            var before = fixture.Settings().Structure.Describe();
            var change = fixture.Commands.Run("settings", "set", "strictness", "quiet");

            Assert.Equal(ExitCode.Passed, change.ExitCode);
            Assert.Equal(before, fixture.Settings().Structure.Describe());
            fixture.Write("Caller.cs", "namespace Demo;\n\nclass Caller { }\n");
            var review = fixture.Commands.Run("review", "--files", "Caller.cs");

            Assert.Equal(ExitCode.Incomplete, review.ExitCode);
            Assert.Contains("not run: structure references", review.Output, StringComparison.Ordinal);
            Assert.Contains("not run: structure layout", review.Output, StringComparison.Ordinal);
            Assert.Contains("not run: structure noCycles", review.Output, StringComparison.Ordinal);
        }
    }

    private static TheoryData<string> CreateStructureChangeCaseNames()
    {
        var names = new TheoryData<string>();

        foreach(var testCase in _structureChangeCases)
        {
            names.Add(testCase.Name);
        }

        return names;
    }

    private static TheoryData<string> CreateDirectionEditCaseNames()
    {
        var names = new TheoryData<string>();

        foreach(var testCase in _directionEditCases)
        {
            names.Add(testCase.Name);
        }

        return names;
    }

    private static StructureChangeCase FindStructureChangeCase(string caseName)
    {
        foreach(var testCase in _structureChangeCases)
        {
            if(string.CompareOrdinal(testCase.Name, caseName) == 0)
                return testCase;
        }

        throw new InvalidOperationException("Unknown structure change case: " + caseName);
    }

    private static DirectionEditCase FindDirectionEditCase(string caseName)
    {
        foreach(var testCase in _directionEditCases)
        {
            if(string.CompareOrdinal(testCase.Name, caseName) == 0)
                return testCase;
        }

        throw new InvalidOperationException("Unknown direction edit case: " + caseName);
    }

    private static StructureChange Apply(StructureService service, string folder, StructureEditInput input)
    {
        if(string.CompareOrdinal(input.Action, "add-module") == 0)
            return service.AddModule(folder, input.Name);

        if(string.CompareOrdinal(input.Action, "rename-module") == 0)
            return service.RenameModule(folder, input.Name, input.Value);

        if(string.CompareOrdinal(input.Action, "remove-module") == 0)
            return service.RemoveModule(folder, input.Name);

        if(string.CompareOrdinal(input.Action, "add-part") == 0)
            return service.AddPart(folder, input.Name, input.Value);

        if(string.CompareOrdinal(input.Action, "remove-part") == 0)
            return service.RemovePart(folder, input.Name, input.Value);

        return service.SetDirection(folder, input.Name, input.Value, string.CompareOrdinal(input.Action, "allow") == 0);
    }

    private static bool ContainsDirection(IReadOnlyList<StructureDirection> directions, StructureDirection target)
    {
        foreach(var direction in directions)
        {
            if(direction == target)
                return true;
        }

        return false;
    }

    private static bool ContainsText(IReadOnlyList<string> items, string target)
    {
        foreach(var item in items)
        {
            if(string.CompareOrdinal(item, target) == 0)
                return true;
        }

        return false;
    }

    private static List<string> ModuleNames(IReadOnlyList<ModuleDefinition> modules)
    {
        var names = new List<string>(modules.Count);

        foreach(var module in modules)
        {
            names.Add(module.Name);
        }

        return names;
    }

    private static ModuleDefinition FindModule(IReadOnlyList<ModuleDefinition> modules, string name)
    {
        ModuleDefinition match = null;

        foreach(var module in modules)
        {
            if(string.CompareOrdinal(module.Name, name) == 0)
            {
                Assert.Null(match);
                match = module;
            }
        }

        return match;
    }

    private static List<string> ReportModuleNames(IReadOnlyList<StructureModuleReport> modules)
    {
        var names = new List<string>(modules.Count);

        foreach(var module in modules)
        {
            names.Add(module.Name);
        }

        return names;
    }

    private static StructureModuleReport FindModuleReport(IReadOnlyList<StructureModuleReport> modules, string name)
    {
        StructureModuleReport match = null;

        foreach(var module in modules)
        {
            if(string.CompareOrdinal(module.Name, name) == 0)
            {
                Assert.Null(match);
                match = module;
            }
        }

        Assert.NotNull(match);
        return match;
    }

    private static List<string> SplitNonEmptyLines(string text)
    {
        var lines = new List<string>();
        var remaining = text.AsSpan();
        var newline = Environment.NewLine.AsSpan();

        while(remaining.Length > 0)
        {
            var index = remaining.IndexOf(newline);

            if(index < 0)
            {
                if(remaining.Length > 0)
                    lines.Add(remaining.ToString());

                return lines;
            }

            if(index > 0)
                lines.Add(remaining.Slice(0, index).ToString());

            remaining = remaining.Slice(index + newline.Length);
        }

        return lines;
    }

    private static StructureService Service(RulesFixture fixture)
    {
        var data = fixture.Commands.DataFolder;
        var files = new SystemFileSystem();

        return new StructureService(new StructureServiceParts
        {
            Files = files,
            SettingsLock = new FileSettingsLock(data),
            Languages = new List<ILanguage> { new TestLanguage() },
            Git = new FakeGit(fixture.Folder),
            Judgments = new FileStructureJudgments(data, files)
        });
    }

    private static void AssertUnrelatedSettings(string after)
    {
        using(var oldDocument = JsonDocument.Parse(Settings))
        {
            using(var newDocument = JsonDocument.Parse(after))
            {
                var before = oldDocument.RootElement;
                var updated = newDocument.RootElement;

                Assert.True(JsonElement.DeepEquals(before.GetProperty("rules"), updated.GetProperty("rules")));
                Assert.True(JsonElement.DeepEquals(before.GetProperty("strictness"), updated.GetProperty("strictness")));
                foreach(var key in _preservedStructureKeys)
                {
                    Assert.True(JsonElement.DeepEquals(before.GetProperty("structure").GetProperty(key), updated.GetProperty("structure").GetProperty(key)));
                }
            }
        }
    }

    private static Action<string, string> ReplacementReadFor(string action, string newer)
    {
        if(string.CompareOrdinal(action, "deny-write") == 0)
            return DeniedReplacementRead.AfterRead;

        if(string.CompareOrdinal(action, "stale-write") == 0)
            return new NewerSettingsEdit(newer).AfterRead;

        return QuietRead.After;
    }
}