using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Headless.XUnit;
using CF.App.Parts;
using CF.App.Rules;
using CF.App.Rules.Page;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Rules;
using CF.Core.Code;
using CF.Core.Collections;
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
    private static readonly string[] _mixedRuleIds = new string[] { "TEAM001", "TEAM002", "TEAM003", "TEAM004", "CA1000", "CA1001", "IDE0005", "CS8600" };
    private static readonly string[] _team001Alone = new string[] { "TEAM001" };
    private static readonly string[] _ca1000AndCa1001 = new string[] { "CA1000", "CA1001" };
    private static readonly string[] _ca1001Alone = new string[] { "CA1001" };
    private static readonly string[] _documentedRules = new string[] { "TEAM002", "TEAM003" };
    private static readonly string[] _team002Alone = new string[] { "TEAM002" };
    private static readonly string[] _offRules = new string[] { "TEAM003", "IDE0005" };
    private static readonly bool[] _noneDimmed = new bool[] { false, false, false, false };
    private static readonly bool[] _dimmedUnderBlocks = new bool[] { true, true, true, false };
    private static readonly bool[] _dimmedUnderWarns = new bool[] { false, true, true, true };
    private static readonly bool[] _dimmedUnderOff = new bool[] { true, false, false, true };

    /// <summary>
    /// The rules of .editorconfig follow the team's rules in one list, and the search and the effect filter both have to hold for
    /// a rule of either kind to be shown.
    /// </summary>
    [AvaloniaFact]
    public async Task MixedRuleListIntersectsSearchAndEffect()
    {
        var fileRules = new FileRule[]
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

            Assert.Equal(_mixedRuleIds, host.RowIds());
            Assert.Equal(8, model.CountOf(RuleFilter.All));
            Assert.Equal(2, model.CountOf(RuleFilter.Blocks));
            Assert.Equal(3, model.CountOf(RuleFilter.Warns));
            Assert.Equal(2, model.CountOf(RuleFilter.Off));

            // the search reads the id and the title, whatever the case, in both groups
            model.SearchText = "BRACES";
            Assert.Equal(_team001Alone, host.RowIds());
            model.SearchText = "ca100";
            Assert.Equal(_ca1000AndCa1001, host.RowIds());
            model.SearchText = "Dispos";
            Assert.Equal(_ca1001Alone, host.RowIds());
            model.SearchText = "documented";
            Assert.Equal(_documentedRules, host.RowIds());

            // the search and the effect both have to hold; a rule that is off blocks and warns nothing
            model.SelectedFilter = FilterSegments.FirstFor(model.Filters, RuleFilter.Warns);
            Assert.Equal(_team002Alone, host.RowIds());
            model.SelectedFilter = FilterSegments.FirstFor(model.Filters, RuleFilter.Blocks);
            Assert.Empty(host.RowIds());
            Assert.True(model.HasNoMatch);

            model.SearchText = string.Empty;
            model.SelectedFilter = FilterSegments.FirstFor(model.Filters, RuleFilter.Off);
            Assert.Equal(_offRules, host.RowIds());
        }
    }

    /// <summary>
    /// A rule set only for some files says its effect and where it holds, and that it is not set elsewhere, also when it is set
    /// the same way in a second place.
    /// </summary>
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
        var row = new FileRuleRowViewModel(rule, OpenNoLine);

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

    /// <summary>
    /// A rule that warns in two places opens the line of each place it is moved to, in the order of the keyboard.
    /// </summary>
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
        Assert.Equal(2, opened.Count);
        Assert.Equal(9, opened[0]);
        Assert.Equal(4, opened[1]);
    }

    /// <summary>
    /// The links of a rule's places follow the order of the keyboard and open their own lines, the link to more places opens the
    /// rule's page, and going back opens the last place again.
    /// </summary>
    [AvaloniaFact]
    public void PlaceLinksFollowKeyboardOrderAndOpenTheirOwnLines()
    {
        var main = RulesHost.Place("*.cs", 4, "warning", Severity.Warn);
        var production = RulesHost.Place("src/**.cs", 7, "error", Severity.Block);
        var other = WithCopiesOnLines(production, 8, 4);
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
        var pages = new PageRequests();

        row.OpenPageRequested += pages.OnOpenPageRequested;

        Assert.Equal("line 7, line 8, line 4", string.Join(", ", LineTexts(row.VisiblePlaces)));
        Assert.Equal("3 more places", row.MorePlacesText);

        for(var i = 0; i < row.VisiblePlaces.Count; i++)
        {
            row.MoveRight();
            row.OpenFileCommand.Execute(null);
        }

        Assert.Equal("7, 8, 4", string.Join(", ", opened));
        row.MoveRight();
        row.OpenFileCommand.Execute(null);
        Assert.True(pages.Requested);
        row.MoveLeft();
        row.OpenFileCommand.Execute(null);
        Assert.Equal(4, opened[opened.Count - 1]);
        row.ResetPart();
        Assert.Equal(RowPart.Row, row.Part);
    }

    /// <summary>
    /// An effect filter dims the places of a rule that do not match it, without changing the row, its places or, under All, its
    /// spoken name.
    /// </summary>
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

            Assert.Equal("line 18, line 21, line 24, line 14", string.Join(", ", LineTexts(places)));
            Assert.Contains("blocks everywhere else, line 14", spoken, StringComparison.Ordinal);

            foreach(var filter in model.Filters)
            {
                Assert.True(filter.Count > 0);
                model.SelectedFilter = filter;
                Assert.Same(row, Assert.Single(model.Items.OfType<FileRuleRowViewModel>()));
                Assert.Equal("Varies", row.EffectWord);
                Assert.False(row.MarkIsBlock);
                Assert.Same(places, row.VisiblePlaces);
                Assert.Equal(DimmedPlacesUnder(filter.Filter), DimFlags(row.VisiblePlaces));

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

    /// <summary>
    /// The row and the page of a rule set in several places describe each place, and a place on the page opens its own line.
    /// </summary>
    [AvaloniaFact]
    public async Task ScopedRowAndPageDescribeEachPlace()
    {
        using(var host = new RulesHost(fileRules: new FileRule[] { RulesHost.ScopedRule() }))
        {
            await host.Loaded;

            var row = Assert.Single(host.Model.Items.OfType<FileRuleRowViewModel>());

            Assert.Equal(4, row.VisiblePlaces.Count);
            Assert.Equal("warns in tests/**/*.cs, line 18", row.VisiblePlaces[0].SpokenName);
            Assert.Equal("off in **/Generated/*.cs, line 21", row.VisiblePlaces[1].SpokenName);
            Assert.Equal("off in *.Designer.cs, line 24", row.VisiblePlaces[2].SpokenName);
            Assert.Equal("blocks everywhere else, line 14", row.VisiblePlaces[3].SpokenName);
            host.Model.SelectedItem = row;
            Assert.Equal(new List<string> { "Open at line 14", "Open at line 18", "Open at line 21", "Open at line 24" }, ButtonTexts(host.Model.FileRules.Page.Places));
            var opened = new OpenLineRequests();

            host.Model.FileRules.OpenLineRequested += opened.OnOpenLineRequested;
            host.Model.FileRules.Page.Places[1].OpenCommand.Execute(null);
            Assert.Equal(18, opened.Last.Line);
        }
    }

    /// <summary>
    /// The page of a rule of .editorconfig marks the line it is set at and the effect in force, opens the right file, refuses a
    /// change, and follows the file when it changes the rule or drops it.
    /// </summary>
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

        using(var host = new RulesHost(fileRules: new FileRule[] { rule }))
        {
            await host.Loaded;
            var model = host.Model;
            var opened = new OpenLineRequests();

            model.FileRules.OpenLineRequested += opened.OnOpenLineRequested;

            var row = Assert.Single(model.Items.OfType<FileRuleRowViewModel>());

            model.SelectedItem = row;

            Assert.True(model.ShowsFilePage);
            Assert.Equal("CA1000", model.FileRules.Page.Id);
            var marked = Assert.Single(CurrentLines(model.FileRules.Page.Lines));

            Assert.Equal(4, marked.Number);
            Assert.Contains("CA1000", marked.Text, StringComparison.Ordinal);
            Assert.Equal("Blocks", Assert.Single(CurrentSettings(model.FileRules.Page.Settings)).EffectWord);

            row.OpenFileCommand.Execute(null);
            Assert.Equal(new OpenLineRequest(Path.Combine(host.RepositoryPath, ".editorconfig"), 4), Assert.Single(opened.Requests));

            // The row can open the source or the rule page, and the file still refuses a change.
            var commands = CommandPropertyNames(typeof(FileRuleRowViewModel));

            StableSort.Sort(commands, string.CompareOrdinal);
            Assert.Equal("OpenFileCommand, OpenPageCommand", string.Join(", ", commands));
            var before = host.SettingsBytes();

            model.SetEnabled("CA1000", false);
            Assert.NotNull(model.BannerText);
            Assert.Equal(before, host.SettingsBytes());

            // the file changes the severity: the same row and the page follow
            host.SetFileRules(new FileRule[]
            {
                RulesHost.FileRule(new FileRuleSample
                {
                    Id = "CA1000",
                    Title = "Do not declare static members on generic types",
                    State = FileRuleState.On,
                    Severity = Severity.Warn,
                    Line = 4,
                    Setting = "warning"
                })
            });
            var arrived = Signals.FileRulesArrived(model);

            host.EditorConfig.Raise();
            await arrived;
            Assert.Same(row, Assert.Single(model.Items.OfType<FileRuleRowViewModel>()));
            Assert.Equal(Severity.Warn, row.Rule.Severity);
            Assert.Equal("Warns", Assert.Single(CurrentSettings(model.FileRules.Page.Settings)).EffectWord);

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

    /// <summary>
    /// The table on the page of a rule of .editorconfig says which settings block, warn and are off under the strictness in force,
    /// and marks the row of the rule's own setting.
    /// </summary>
    /// <param name="strictness">The strictness the settings file sets.</param>
    /// <param name="expectedRows">The rows of the table, each its effect and its settings, one after the other.</param>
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

        using(var host = new RulesHost(settings, new FileRule[] { rule }))
        {
            await host.Loaded;

            host.Model.SelectedItem = Assert.Single(host.Model.Items.OfType<FileRuleRowViewModel>());

            var rows = host.Model.FileRules.Page.Settings;

            Assert.Equal(expectedRows, string.Join("|", TableRows(rows)));
            Assert.Contains("warning", Assert.Single(CurrentSettings(rows)).Words, StringComparison.Ordinal);
        }
    }

    private static void OpenNoLine(int line)
    {
    }

    private static List<FileRulePlace> WithCopiesOnLines(FileRulePlace place, int firstLine, int count)
    {
        var places = new List<FileRulePlace> { place };

        for(var i = 0; i < count; i++)
        {
            places.Add(place with { Line = firstLine + i });
        }

        return places;
    }

    private static List<string> LineTexts(IReadOnlyList<FileRowPlace> places)
    {
        var texts = new List<string>();

        foreach(var place in places)
        {
            texts.Add(place.LineText);
        }

        return texts;
    }

    private static List<bool> DimFlags(IReadOnlyList<FileRowPlace> places)
    {
        var flags = new List<bool>();

        foreach(var place in places)
        {
            flags.Add(place.IsDimmed);
        }

        return flags;
    }

    private static bool[] DimmedPlacesUnder(RuleFilter filter)
    {
        switch(filter)
        {
            case RuleFilter.All:
                return _noneDimmed;
            case RuleFilter.Blocks:
                return _dimmedUnderBlocks;
            case RuleFilter.Warns:
                return _dimmedUnderWarns;
            case RuleFilter.Off:
                return _dimmedUnderOff;
            default:
                throw new InvalidOperationException();
        }
    }

    private static List<string> ButtonTexts(IReadOnlyList<FilePlaceViewModel> places)
    {
        var texts = new List<string>();

        foreach(var place in places)
        {
            texts.Add(place.ButtonText);
        }

        return texts;
    }

    private static List<FileLineViewModel> CurrentLines(IReadOnlyList<FileLineViewModel> lines)
    {
        var current = new List<FileLineViewModel>();

        foreach(var line in lines)
        {
            if(line.IsCurrent)
                current.Add(line);
        }

        return current;
    }

    private static List<FileSettingRowViewModel> CurrentSettings(IReadOnlyList<FileSettingRowViewModel> settings)
    {
        var current = new List<FileSettingRowViewModel>();

        foreach(var setting in settings)
        {
            if(setting.IsCurrent)
                current.Add(setting);
        }

        return current;
    }

    private static List<string> TableRows(IReadOnlyList<FileSettingRowViewModel> rows)
    {
        var texts = new List<string>();

        foreach(var row in rows)
        {
            texts.Add($"{row.EffectWord}:{row.Words}");
        }

        return texts;
    }

    private static List<string> CommandPropertyNames(Type type)
    {
        var names = new List<string>();

        foreach(var property in type.GetProperties())
        {
            if(typeof(ICommand).IsAssignableFrom(property.PropertyType))
                names.Add(property.Name);
        }

        return names;
    }
}