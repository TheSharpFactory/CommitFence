using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CF.App.Rules;
using CF.App.Tests.Support.Rules;
using CF.Core.Code;
using CF.Core.Findings;
using Xunit;

namespace CF.App.Tests.Support;

/// <summary>
/// The pictures of the Rules screen: a rule open beside the list, Try it on a rule with paths and on a rule that reads a file name,
/// a rule of .editorconfig with its places, and a rule that is set in the file for one place only.
/// </summary>
internal static class RuleListPictures
{
    public static async Task SaveAsync(ScreenshotSession session)
    {
        var shell = session.Shell;
        var host = session.Host;
        var folder = session.Folder;
        var theme = session.Theme;

        // Rules, with a rule open beside the list
        Assert.NotNull(shell.Model.Rules.SelectedRule);
        host.Save(folder, $"rules-{theme}-1440x900.png");

        await SaveTryItOnPathsAsync(session);
        await SaveTryItOnFileNameAsync(session);

        shell.Model.Rules.SelectedItem = RuleListRows.FileRowWithId(shell.Model.Rules, "IDE0055");
        host.Pump();
        host.Save(folder, $"rules-file-page-{theme}-1440.png");
        session.Window.Width = 760;
        host.Pump();
        host.Save(folder, $"rules-places-{theme}-760.png");
        shell.Model.Rules.OpenSelectedRule();
        host.Save(folder, $"rule-page-{theme}-760.png");
        session.Window.Width = 1440;
        host.Pump();

        await SaveFileRuleSetForOnePlaceAsync(session);
    }

    private static async Task SaveTryItOnPathsAsync(ScreenshotSession session)
    {
        // Try it on a rule that has paths: the note under the box
        var settings = SettingsText.Four.Replace("\"id\": \"TEAM001\",", "\"id\": \"TEAM001\",\n            \"paths\": [\"src/**/*.cs\", \"lib/**/*.cs\"],", StringComparison.Ordinal);

        using(var pathsShell = new ShellHost(new ShellHostParts { Settings = settings }))
        {
            session.Window.DataContext = pathsShell.Model;
            pathsShell.Model.Rules.SelectedItem = RuleListRows.TeamRowWithId(pathsShell.Model.Rules, "TEAM001");

            var pathsTryIt = pathsShell.Model.Rules.CurrentPage.TryIt;

            pathsTryIt.LoadExampleCommand.Execute(null);
            await Signals.Idle(pathsTryIt);
            session.Host.Pump();
            session.Host.Save(session.Folder, $"rules-try-paths-{session.Theme}-1440x900.png");
        }
    }

    private static async Task SaveTryItOnFileNameAsync(ScreenshotSession session)
    {
        var window = session.Window;
        var host = session.Host;
        var settings = /*lang=json,strict*/ """{"rules":[{"id":"NAME","language":"csharp","for":"class","severity":"block","title":"Match the file name","require":{"isNamedLikeFile":true}}]}""";

        using(var fileNameShell = new ShellHost(new ShellHostParts { Settings = settings }))
        {
            window.DataContext = fileNameShell.Model;

            var fileNameTryIt = fileNameShell.Model.Rules.CurrentPage.TryIt;

            await Signals.Idle(fileNameTryIt);
            Assert.True(fileNameTryIt.ReadsFileName);
            Assert.Equal("commitfence rules try NAME <file>", fileNameTryIt.Command);
            host.Save(session.Folder, $"rules-try-file-name-{session.Theme}-1440x900.png");
            window.Width = 760;
            host.Pump();
            fileNameShell.Model.Rules.OpenSelectedRule();
            host.Save(session.Folder, $"rules-try-file-name-{session.Theme}-760x900.png");
            window.Width = 1440;
            window.DataContext = session.Shell.Model;
            host.Pump();
        }
    }

    private static async Task SaveFileRuleSetForOnePlaceAsync(ScreenshotSession session)
    {
        var window = session.Window;
        var host = session.Host;
        var folder = session.Folder;
        var theme = session.Theme;
        var general = RulesHost.Place("*.cs", 8, "warning", Severity.Warn);
        var production = new FileRulePlace("src/Production/**", 18)
        {
            Setting = "error",
            State = FileRuleState.On,
            Severity = Severity.Block,
            Lines = Array.Empty<FileLine>(),
            Matches = IsProductionPath
        };
        var mixed = new FileRule
        {
            Id = "CA1822",
            Title = "Mark members as static",
            File = ".editorconfig",
            Language = "C#",
            Main = general,
            Exceptions = new FileRulePlace[] { production }
        };
        var mixedRules = new List<FileRule>();

        foreach(var rule in session.FileRules)
        {
            mixedRules.Add(string.CompareOrdinal(rule.Id, mixed.Id) == 0 ? mixed : rule);
        }

        using(var mixedShell = new ShellHost(new ShellHostParts { FileRules = mixedRules }))
        {
            var rules = mixedShell.Model.Rules;
            var mixedArrived = Signals.FileRulesArrived(rules);

            window.DataContext = mixedShell.Model;
            await mixedArrived;
            rules.SelectedItem = RuleListRows.TeamRowWithId(rules, "TEAM001");
            rules.OpenSelectedRule();
            host.Pump();
            host.Save(folder, $"rules-mixed-{theme}-1440.png");
            rules.SelectedFilter = FilterSegments.OnlyFor(rules.Filters, RuleFilter.Blocks);
            host.Pump();
            host.Save(folder, $"rules-mixedblocks-{theme}-1440.png");
            rules.SelectedFilter = FilterSegments.OnlyFor(rules.Filters, RuleFilter.All);

            var scoped = new FileRule
            {
                Id = mixed.Id,
                Title = mixed.Title,
                File = mixed.File,
                Language = mixed.Language,
                Exceptions = new FileRulePlace[] { production with { Pattern = "src/**.cs" } }
            };

            RuleListRows.FileRowWithId(rules, scoped.Id).Update(scoped);
            host.Save(folder, $"rules-scoped-only-{theme}-1440.png");
            window.DataContext = session.Shell.Model;
            host.Pump();
        }
    }

    private static bool IsProductionPath(string path)
    {
        return path.StartsWith("src/Production/", StringComparison.Ordinal);
    }
}