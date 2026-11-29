using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Headless.XUnit;
using CF.App.Rules;
using CF.App.Tests.Support;
using CF.Core.Code;
using CF.Core.Findings;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The Rules screen's rules of .editorconfig: how they sit in the list beside the team's rules, the places a rule is set in and
/// the lines they open, and the page of one of them, with the file it comes from and the strictness in force. Only the listing of
/// .editorconfig is the test's.
/// </summary>
public sealed class FileRulesScreenTests
{
    [AvaloniaFact]
    public async Task MixedRuleListIntersectsSearchAndEffect()
    {
        var fileRules = new[]
        {
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "CA1000",
                Title = "Do not declare static members on generic types",
                State = FileRuleState.On,
                Severity = Severity.Block,
                Line = 4
            }),
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "CA1001",
                Title = "Types that own disposable fields should be disposable",
                State = FileRuleState.On,
                Severity = Severity.Warn,
                Line = 8,
                Setting = "warning"
            }),
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "IDE0005",
                Title = "Remove unnecessary usings",
                State = FileRuleState.Off,
                Severity = null,
                Line = 12,
                Setting = "silent"
            }),
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "CS8600",
                Title = "Converting null literal",
                State = FileRuleState.OwnDefault,
                Severity = null,
                Line = 16,
                Setting = "default"
            })
        };

        using(var host = new RulesHost(fileRules: fileRules))
        {
            await host.Loaded;
            var model = host.Model;

            Assert.Equal(new[] { "TEAM001", "TEAM002", "TEAM003", "TEAM004", "CA1000", "CA1001", "IDE0005", "CS8600" }, host.RowIds());
            Assert.Equal(8, model.CountOf(RuleFilter.All));
            Assert.Equal(2, model.CountOf(RuleFilter.Blocks));
            Assert.Equal(3, model.CountOf(RuleFilter.Warns));
            Assert.Equal(2, model.CountOf(RuleFilter.Off));

            // the search reads the id and the title, whatever the case, in both groups
            model.SearchText = "BRACES";
            Assert.Equal(new[] { "TEAM001" }, host.RowIds());
            model.SearchText = "ca100";
            Assert.Equal(new[] { "CA1000", "CA1001" }, host.RowIds());
            model.SearchText = "Dispos";
            Assert.Equal(new[] { "CA1001" }, host.RowIds());
            model.SearchText = "documented";
            Assert.Equal(new[] { "TEAM002", "TEAM003" }, host.RowIds());

            // the search and the effect both have to hold; a rule that is off blocks and warns nothing
            model.SelectedFilter = model.Filters.First(segment => segment.Filter == RuleFilter.Warns);
            Assert.Equal(new[] { "TEAM002" }, host.RowIds());
            model.SelectedFilter = model.Filters.First(segment => segment.Filter == RuleFilter.Blocks);
            Assert.Empty(host.RowIds());
            Assert.True(model.HasNoMatch);

            model.SearchText = string.Empty;
            model.SelectedFilter = model.Filters.First(segment => segment.Filter == RuleFilter.Off);
            Assert.Equal(new[] { "TEAM003", "IDE0005" }, host.RowIds());
        }
    }

    [AvaloniaFact]
    public void ScopedOnlyRuleShowsItsEffectAndScope()
    {
        var production = RulesHost.Place("src/**.cs", 7, "error", Severity.Block);
        var rule = new FileRule
        {
            Id = "CA1822",
            Title = "Mark members as static",
            File = ".editorconfig",
            Language = "C#",
            Exceptions = new FileRulePlace[] { production }
        };
        var row = new FileRuleRowViewModel(rule, _ => { });

        Assert.Equal("Blocks", row.EffectWord);
        Assert.False(row.IsUnset);
        Assert.Equal("Blocks only in src/**.cs; not set elsewhere", Assert.Single(row.OtherEffects).Spoken);
        Assert.Equal("CA1822, Mark members as static. Blocks only in src/**.cs; not set elsewhere. Set at line 7.", row.SpokenName);

        row.Update(new FileRule
        {
            Id = rule.Id,
            Title = rule.Title,
            File = rule.File,
            Language = rule.Language,
            Exceptions = new FileRulePlace[] { production, production with { Pattern = "tests/**.cs", Line = 10 } }
        });
        Assert.Equal(2, row.VisiblePlaces.Count);
        Assert.False(row.Varies);
        Assert.Equal("not set elsewhere", row.ElsewhereText);
        Assert.Contains("not set elsewhere", row.SpokenName, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void TwoWarningPlacesOpenTheirOwnLines()
    {
        var main = RulesHost.Place("*.cs", 4, "warning", Severity.Warn);
        var payments = main with { Pattern = "src/Payments/**", Line = 9 };
        var opened = new List<int>();
        var rule = new FileRule
        {
            Id = "CA2007",
            Title = "Consider calling ConfigureAwait",
            File = ".editorconfig",
            Language = "C#",
            Main = main,
            Exceptions = new FileRulePlace[] { payments }
        };
        var row = new FileRuleRowViewModel(rule, opened.Add);

        Assert.Equal("Warns", row.EffectWord);
        Assert.False(row.Varies);
        Assert.Equal(2, row.VisiblePlaces.Count);
        Assert.False(row.ShowsLine);
        Assert.Null(row.ElsewhereText);
        row.MoveRight();
        row.OpenFileCommand.Execute(null);
        row.MoveRight();
        row.OpenFileCommand.Execute(null);
        Assert.Collection(opened, line => Assert.Equal(9, line), line => Assert.Equal(4, line));
    }

    [AvaloniaFact]
    public void PlaceLinksFollowKeyboardOrderAndOpenTheirOwnLines()
    {
        var main = RulesHost.Place("*.cs", 4, "warning", Severity.Warn);
        var production = RulesHost.Place("src/**.cs", 7, "error", Severity.Block);
        var other = Enumerable.Range(8, 4).Select(line => production with { Line = line }).Prepend(production).ToList();
        var rule = new FileRule
        {
            Id = "CA1822",
            Title = "Mark members as static",
            File = ".editorconfig",
            Language = "C#",
            Main = main,
            Exceptions = other
        };
        var opened = new List<int>();
        var row = new FileRuleRowViewModel(rule, opened.Add);
        var opensPage = false;

        row.OpenPageRequested += () => opensPage = true;

        Assert.Equal("line 7, line 8, line 4", string.Join(", ", row.VisiblePlaces.Select(place => place.LineText)));
        Assert.Equal("3 more places", row.MorePlacesText);
        for(var i = 0; i < row.VisiblePlaces.Count; i++)
        {
            row.MoveRight();
            row.OpenFileCommand.Execute(null);
        }

        Assert.Equal("7, 8, 4", string.Join(", ", opened));
        row.MoveRight();
        row.OpenFileCommand.Execute(null);
        Assert.True(opensPage);
        row.MoveLeft();
        row.OpenFileCommand.Execute(null);
        Assert.Equal(4, opened[^1]);
        row.ResetPart();
        Assert.Equal(RowPart.Row, row.Part);
    }

    [AvaloniaFact]
    public async Task AFilterDimsNonMatchingPlacesWithoutChangingTheRow()
    {
        var rule = RulesHost.ScopedRule();

        using(var host = new RulesHost(fileRules: new FileRule[] { rule }))
        {
            await host.Loaded;
            var model = host.Model;

            var row = Assert.Single(model.Items.OfType<FileRuleRowViewModel>());
            var places = row.VisiblePlaces;
            var spoken = row.SpokenName;

            Assert.Equal("line 18, line 21, line 24, line 14", string.Join(", ", places.Select(place => place.LineText)));
            Assert.Contains("blocks everywhere else, line 14", spoken, StringComparison.Ordinal);
            foreach(var filter in model.Filters)
            {
                Assert.True(filter.Count > 0);
                model.SelectedFilter = filter;
                Assert.Same(row, Assert.Single(model.Items.OfType<FileRuleRowViewModel>()));
                Assert.Equal("Varies", row.EffectWord);
                Assert.False(row.MarkIsBlock);
                Assert.Same(places, row.VisiblePlaces);
                Assert.Equal(filter.Filter switch
                {
                    RuleFilter.All => [false, false, false, false],
                    RuleFilter.Blocks => [true, true, true, false],
                    RuleFilter.Warns => [false, true, true, true],
                    RuleFilter.Off => [true, false, false, true],
                    _ => throw new InvalidOperationException()
                }, row.VisiblePlaces.Select(place => place.IsDimmed));
                if(filter.Filter == RuleFilter.All)
                {
                    Assert.Equal(spoken, row.SpokenName);
                }
                else
                {
                    Assert.Contains(" Also: ", row.SpokenName, StringComparison.Ordinal);
                }
            }
        }
    }

    [AvaloniaFact]
    public async Task ScopedRowAndPageDescribeEachPlace()
    {
        using(var host = new RulesHost(fileRules: new FileRule[] { RulesHost.ScopedRule() }))
        {
            await host.Loaded;

            var row = Assert.Single(host.Model.Items.OfType<FileRuleRowViewModel>());

            Assert.Collection(row.VisiblePlaces,
                place => Assert.Equal("warns in tests/**/*.cs, line 18", place.SpokenName),
                place => Assert.Equal("off in **/Generated/*.cs, line 21", place.SpokenName),
                place => Assert.Equal("off in *.Designer.cs, line 24", place.SpokenName),
                place => Assert.Equal("blocks everywhere else, line 14", place.SpokenName));
            host.Model.SelectedItem = row;
            Assert.Equal(new List<string> { "Open at line 14", "Open at line 18", "Open at line 21", "Open at line 24" }, host.Model.FileRules.Page.Places.Select(place => place.ButtonText));
            var opened = 0;

            host.Model.FileRules.OpenLineRequested += (_, line) => opened = line;
            host.Model.FileRules.Page.Places[1].OpenCommand.Execute(null);
            Assert.Equal(18, opened);
        }
    }

    [AvaloniaFact]
    public async Task FileRulePageTracksTheSourceAndOpensTheRightFile()
    {
        var rule = RulesHost.FileRule(new FileRuleSample
        {
            Id = "CA1000",
            Title = "Do not declare static members on generic types",
            State = FileRuleState.On,
            Severity = Severity.Block,
            Line = 4
        });

        using(var host = new RulesHost(fileRules: new[] { rule }))
        {
            await host.Loaded;
            var model = host.Model;
            var opened = new List<string>();

            model.FileRules.OpenLineRequested += (path, line) => opened.Add($"{path}:{line}");

            var row = Assert.Single(model.Items.OfType<FileRuleRowViewModel>());

            model.SelectedItem = row;

            Assert.True(model.ShowsFilePage);
            Assert.Equal("CA1000", model.FileRules.Page.Id);
            var marked = Assert.Single(model.FileRules.Page.Lines, line => line.IsCurrent);

            Assert.Equal(4, marked.Number);
            Assert.Contains("CA1000", marked.Text, StringComparison.Ordinal);
            Assert.Equal("Blocks", Assert.Single(model.FileRules.Page.Settings, setting => setting.IsCurrent).EffectWord);

            row.OpenFileCommand.Execute(null);
            Assert.Equal(Path.Combine(host.RepositoryPath, ".editorconfig") + ":4", Assert.Single(opened));

            // The row can open the source or the rule page, and the file still refuses a change.
            var commands = typeof(FileRuleRowViewModel).GetProperties().Where(property => typeof(ICommand).IsAssignableFrom(property.PropertyType)).Select(property => property.Name);

            Assert.Equal("OpenFileCommand, OpenPageCommand", string.Join(", ", commands.OrderBy(name => name, StringComparer.Ordinal)));
            var before = host.SettingsBytes();

            model.SetEnabled("CA1000", false);
            Assert.NotNull(model.BannerText);
            Assert.Equal(before, host.SettingsBytes());

            // the file changes the severity: the same row and the page follow
            host.SetFileRules(new[] { RulesHost.FileRule(new FileRuleSample
            {
                Id = "CA1000",
                Title = "Do not declare static members on generic types",
                State = FileRuleState.On,
                Severity = Severity.Warn,
                Line = 4,
                Setting = "warning"
            }) });
            var arrived = Signals.FileRulesArrived(model);

            host.EditorConfig.Raise();
            await arrived;
            Assert.Same(row, Assert.Single(model.Items.OfType<FileRuleRowViewModel>()));
            Assert.Equal(Severity.Warn, row.Rule.Severity);
            Assert.Equal("Warns", Assert.Single(model.FileRules.Page.Settings, setting => setting.IsCurrent).EffectWord);

            // the file drops the rule: its row goes and the selection moves to a rule that is still there
            host.SetFileRules(new List<FileRule>());
            arrived = Signals.FileRulesArrived(model);
            host.EditorConfig.Raise();
            await arrived;
            Assert.Empty(model.Items.OfType<FileRuleRowViewModel>());
            Assert.Null(model.SelectedFileRule);
            Assert.IsType<TeamRuleRowViewModel>(model.SelectedItem);
        }
    }

    [AvaloniaTheory]
    [InlineData("quiet", "Blocks:error|Warns:warning|Off:suggestion, silent, none")]
    [InlineData("standard", "Blocks:error|Warns:warning, suggestion|Off:silent, none")]
    [InlineData("strict", "Blocks:error, warning|Warns:suggestion|Off:silent, none")]
    public async Task FileRulePageTableFollowsTheStrictnessInForce(string strictness, string expectedRows)
    {
        var settings = SettingsText.Four.Replace("\"rules\": [", $"\"strictness\": \"{strictness}\",\n    \"rules\": [", StringComparison.Ordinal);
        var severity = strictness == "strict" ? Severity.Block : Severity.Warn;
        var rule = RulesHost.FileRule(new FileRuleSample
        {
            Id = "CA1000",
            Title = "Do not declare static members on generic types",
            State = FileRuleState.On,
            Severity = severity,
            Line = 4,
            Setting = "warning"
        });

        using(var host = new RulesHost(settings, new[] { rule }))
        {
            await host.Loaded;

            host.Model.SelectedItem = Assert.Single(host.Model.Items.OfType<FileRuleRowViewModel>());

            var rows = host.Model.FileRules.Page.Settings;

            Assert.Equal(expectedRows, string.Join("|", rows.Select(row => $"{row.EffectWord}:{row.Words}")));
            Assert.Contains("warning", Assert.Single(rows, row => row.IsCurrent).Words, StringComparison.Ordinal);
        }
    }
}