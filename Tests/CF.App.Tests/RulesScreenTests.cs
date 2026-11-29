using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using CF.App.Parts;
using CF.App.Rules;
using CF.App.Rules.Page;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Rules;
using CF.App.Tests.Support.Screens;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The Rules screen: the list of the team's rules and of the rules of .editorconfig, what a change does to the settings file, the
/// page of a rule and its way of saving, the file changing under an open page, and the rules .editorconfig sets. The rule service
/// is the real one over a settings file in a temporary folder; only the listing of .editorconfig is the test's.
/// </summary>
public sealed class RulesScreenTests
{
    private static readonly string[] _boundWords = new string[] { "is at least" };
    private static readonly string[] _parameterBounds = new string[] { "parameterCount is at least 1", "parameterCount is at most 5" };
    private static readonly string[] _tenAndTwenty = new string[] { "10", "20" };
    private static readonly string[] _fourTeamRules = new string[] { "TEAM001", "TEAM002", "TEAM003", "TEAM004" };
    private static readonly string[] _lastThreeTeamRules = new string[] { "TEAM002", "TEAM003", "TEAM004" };
    private static readonly string[] _fiveTeamRules = new string[] { "TEAM001", "TEAM002", "TEAM003", "TEAM004", "TEAM005" };
    private static readonly string[] _copyAfterTheThird = new string[] { "TEAM001", "TEAM002", "TEAM003", "TEAM005", "TEAM004" };
    private static readonly string[] _withoutTheSecond = new string[] { "TEAM001", "TEAM003", "TEAM004" };

    /// <summary>
    /// Turning a rule off and choosing its effect are written to the settings file at once, the row and the page agree, and the
    /// other rules stay as they were.
    /// </summary>
    [AvaloniaFact]
    public async Task RuleChangesPersistImmediatelyAndAgreeAcrossViews()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var row = host.Row("TEAM002");
            var page = host.Open("TEAM002");
            var othersBefore = Others(host, "TEAM002");

            row.ToggleSwitchCommand.Execute(null);

            var stored = RuleWithId.In(host.StoredRules(), "TEAM002");

            Assert.False(stored.Enabled);
            Assert.Equal(Severity.Warn, stored.Severity);
            Assert.False(row.IsOn);
            Assert.False(page.IsOn);

            page.SelectedEffect = FirstEffectWith(page.Effects, Severity.Block);

            stored = RuleWithId.In(host.StoredRules(), "TEAM002");
            Assert.Equal(Severity.Block, stored.Severity);
            Assert.False(stored.Enabled);
            Assert.Equal(Severity.Block, row.Severity);
            Assert.Equal(Severity.Block, page.Severity);
            Assert.False(row.IsOn);
            Assert.False(page.IsDirty);
            Assert.Equal(othersBefore, Others(host, "TEAM002"));
        }
    }

    /// <summary>
    /// Saving a new title keeps the comparisons the picker does not offer, "is none of" and a range, as the file has them.
    /// </summary>
    [AvaloniaFact]
    public async Task EditingTheTitleKeepsComparisonsThePickerDoesNotOffer()
    {
        var settings = /*lang=json,strict*/ """
            {"rules":[{"id":"R","language":"csharp","for":"method","severity":"warn","title":"Original title",
                "where":{"name":{"not":["Run"]}},
                "require":{"parameterCount":{"atLeast":1,"atMost":5}}}]}
            """;

        using(var host = new RulesHost(settings))
        {
            await host.Loaded;
            var page = host.Open("R");

            Assert.Equal("is none of", Assert.Single(page.WhereFlow.OfType<ConditionViewModel>()).ComparisonWord);
            Assert.Equal(_boundWords, ComparisonWords(page.RequireFlow));
            Assert.True(Assert.Single(page.RequireFlow).IsRange);
            page.Title = "New title";
            Assert.True(page.SaveCommand.CanExecute(null));
            page.SaveCommand.Execute(null);

            var rule = Assert.Single(host.StoredRules());

            Assert.Equal("New title", rule.Title);
            Assert.Equal("name is none of Run", RuleSentence.Condition(Assert.Single(rule.Where)));
            Assert.Equal(_parameterBounds, ConditionSentences.Of(rule.Require));
        }
    }

    /// <summary>
    /// The editor saves the conditions typed on the page, and an edit that is not finished keeps Save off, stays when the person
    /// leaves the rule and comes back, and is thrown away by Discard.
    /// </summary>
    [AvaloniaFact]
    public async Task RuleEditorSavesTypedConditionsAndDiscardsPendingChanges()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM001");
            var first = page.WhereFlow.OfType<ConditionViewModel>().ToList()[0];

            first.OpenPropertyPicker(false);
            first.PropertyPicker.ChooseCommand.Execute(PickerEntries.FirstWithKey(first.PropertyPicker.Items, "lines"));
            first.SetIsOneOf(true);
            first.SetValues(_tenAndTwenty);

            Assert.True(page.IsDirty);
            Assert.True(page.SaveCommand.CanExecute(null));
            page.SaveCommand.Execute(null);

            Assert.False(page.IsDirty);
            var stored = RuleWithId.In(host.StoredRules(), "TEAM001");
            var lines = StoredConditionOn(stored.Where, "lines");

            Assert.Equal(Comparison.IsOneOf, lines.Comparison);
            Assert.Equal(_tenAndTwenty, ValueTexts(lines.ExpectedValues));

            // a flag reads back as "true" or "false", and the test names it as C# writes a bool, so the case is ignored
            Assert.Equal("True", Assert.Single(StoredConditionOn(stored.Where, "bodyFitsOnOneLine").ExpectedValues).ToString(), ignoreCase: true);
            Assert.Equal("False", Assert.Single(StoredConditionOn(stored.Require, "braces").ExpectedValues).ToString(), ignoreCase: true);

            // an edit that is not finished: Save is off, and leaving the rule and coming back finds the edit still there
            page.Edits.AddCondition();
            Assert.True(page.IsDirty);
            Assert.False(page.SaveCommand.CanExecute(null));
            host.Model.SelectedItem = host.Row("TEAM002");
            host.Model.SelectedItem = host.Row("TEAM001");
            Assert.Same(page, host.Model.CurrentPage);
            Assert.True(page.IsDirty);
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Equal(3, page.WhereFlow.OfType<ConditionViewModel>().ToList().Count);

            page.DiscardCommand.Execute(null);

            Assert.False(page.IsDirty);
            var conditions = page.WhereFlow.OfType<ConditionViewModel>().ToList();

            Assert.Equal(2, conditions.Count);
            var restored = EditedConditionOn(conditions, "lines");

            Assert.True(restored.IsOneOf);
            Assert.Equal(_tenAndTwenty, restored.Values);
        }
    }

    /// <summary>
    /// When the settings file changes outside, a clean page follows it, a page with a pending edit keeps what the person typed, a
    /// file that cannot be read keeps the last good list, and a rule removed outside lets its page go.
    /// </summary>
    [AvaloniaFact]
    public async Task ReloadPreservesDirtyTextAndLastReadableRules()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;
            var page = host.Open("TEAM001");

            // a clean page follows the file
            File.WriteAllText(host.SettingsPath, SettingsText.FourWithFirstTitled("Title changed outside"));
            host.Settings.Raise();

            Assert.Equal("Title changed outside", page.Title);
            Assert.False(page.IsDirty);

            // a page with a pending edit keeps what the person typed
            page.Title = "Pending title";
            File.WriteAllText(host.SettingsPath, SettingsText.FourWithFirstTitled("Changed again outside"));
            host.Settings.Raise();
            Assert.Equal("Pending title", page.Title);
            Assert.True(page.IsDirty);

            // a file that cannot be read is a problem, and the list of the last good read stays
            File.WriteAllText(host.SettingsPath, SettingsText.Malformed);
            host.Settings.Raise();
            Assert.NotNull(model.BannerText);
            Assert.True(model.CanOpenSettingsFile);
            Assert.Equal(_fourTeamRules, host.RowIds());

            File.WriteAllText(host.SettingsPath, SettingsText.FourWithFirstTitled("Repaired outside"));
            host.Settings.Raise();
            Assert.Null(model.BannerText);
            Assert.Equal("Pending title", page.Title);

            // the rule that is open is removed by someone else: its page is let go and another rule opens
            host.Service.RemoveRule(host.SettingsPath, "TEAM001");
            host.Settings.Raise();
            Assert.False(model.Holds(page));
            Assert.NotSame(page, model.CurrentPage);
            Assert.NotNull(model.SelectedRule);
            Assert.NotEqual("TEAM001", model.SelectedRule.Id);
            Assert.Equal(_lastThreeTeamRules, host.RowIds());
        }
    }

    /// <summary>
    /// A settings file that is missing or cannot be read offers only the recovery there is, and a change the service refuses shows
    /// its message and leaves the file as it was.
    /// </summary>
    [AvaloniaFact]
    public async Task SettingsFailureOffersOnlyAvailableRecovery()
    {
        using(var missing = new RulesHost(settings: null))
        {
            await missing.Loaded;

            Assert.NotNull(missing.Model.BannerText);
            Assert.False(missing.Model.CanOpenSettingsFile);
        }

        using(var host = new RulesHost(settings: SettingsText.Malformed))
        {
            await host.Loaded;
            var model = host.Model;

            Assert.NotNull(model.BannerText);
            Assert.True(model.CanOpenSettingsFile);
            var opened = new List<string>();

            model.OpenFileRequested += opened.Add;
            model.OpenSettingsFileCommand.Execute(null);
            Assert.Equal(host.SettingsPath, Assert.Single(opened));

            File.WriteAllText(host.SettingsPath, SettingsText.Four);
            host.Settings.Raise();
            Assert.Null(model.BannerText);
            Assert.Equal(4, host.RowIds().Count);

            // a change the service refuses shows its message and leaves the file as it was
            var before = host.SettingsBytes();

            model.SetEnabled("TEAM999", false);
            Assert.NotNull(model.BannerText);
            Assert.Contains("TEAM999", model.BannerText, StringComparison.Ordinal);
            Assert.Equal(before, host.SettingsBytes());
            Assert.Equal(4, host.StoredRules().Count);
        }
    }

    /// <summary>
    /// An edit that makes the sentence invalid cannot be saved: the draft stays on the page and the settings file keeps its bytes.
    /// </summary>
    [AvaloniaFact]
    public async Task RejectedEditKeepsDraftAndOriginalSettings()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM001");
            var before = host.SettingsBytes();

            page.OpenArtifactPicker(false);
            page.ArtifactPicker.ChooseCommand.Execute(PickerEntries.FirstWithKey(page.ArtifactPicker.Items, "method"));

            Assert.True(page.Reasons.HasInvalidCondition);
            Assert.Contains("statements in body", page.Reasons.InvalidText, StringComparison.Ordinal);
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Equal("Fix the sentence to save it.", page.SaveTip);

            page.SaveCommand.Execute(null);

            Assert.True(page.IsDirty);
            Assert.Equal("method", page.ArtifactName);
            Assert.Equal(before, host.SettingsBytes());
        }
    }

    /// <summary>
    /// A new rule is written to the settings file only once it has a title, a kind of code and a requirement, and it is then the
    /// rule selected.
    /// </summary>
    [AvaloniaFact]
    public async Task NewRuleIsWrittenOnlyWhenComplete()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;

            model.NewRule();
            var page = model.CurrentPage;

            Assert.NotNull(page);
            Assert.True(page.IsDraft);
            Assert.Equal("TEAM005", page.Id);
            Assert.False(page.SaveCommand.CanExecute(null));

            page.Title = "Classes are documented too";
            Assert.False(page.SaveCommand.CanExecute(null));
            page.OpenArtifactPicker(false);
            page.ArtifactPicker.ChooseCommand.Execute(PickerEntries.FirstWithKey(page.ArtifactPicker.Items, "class"));
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Equal(4, host.StoredRules().Count);

            page.RequireFlow[0].SetProperty("documentationPresent");
            Assert.True(page.SaveCommand.CanExecute(null));
            page.SaveCommand.Execute(null);

            var stored = host.StoredRules();

            Assert.Equal(_fiveTeamRules, IdsOf(stored));
            var added = stored[stored.Count - 1];

            Assert.Equal("Classes are documented too", added.Title);
            Assert.Equal("class", added.ArtifactType);
            Assert.Equal("documentationPresent", Assert.Single(added.Require).PropertyName);
            Assert.False(model.IsDraftOpen);
            Assert.NotNull(model.SelectedRule);
            Assert.Equal("TEAM005", model.SelectedRule.Id);
            Assert.False(model.CurrentPage.IsDirty);
        }
    }

    /// <summary>
    /// The draft of a new rule stays first in the list and counts under no filter and no search, and discarding it selects again the
    /// row that was selected before.
    /// </summary>
    [AvaloniaFact]
    public async Task DraftStaysFirstAndDoesNotCountUnderAnyFilterOrSearch()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;
            var previous = model.SelectedItem;
            var counts = CountsOf(model.Filters);
            var custom = model.Items.OfType<GroupHeadingViewModel>().ToList()[0];

            model.NewRule();

            var draft = Assert.IsType<DraftRuleRowViewModel>(model.Items[1]);

            draft.Page.Id = "  SEC-004";
            Assert.Same(draft, model.Items[1]);

            foreach(var filter in model.Filters)
            {
                model.SelectedFilter = filter;
                model.SearchText = "does not match";
                Assert.Same(draft, model.Items[1]);
                Assert.Equal(0, custom.Count);
                Assert.Equal(counts, CountsOf(model.Filters));
            }

            model.SearchText = "";
            model.SelectedFilter = model.Filters[0];
            model.DiscardDraft();
            Assert.DoesNotContain(draft, model.Items);
            Assert.Same(previous, model.SelectedItem);
        }
    }

    /// <summary>
    /// The ID of a draft is checked while it is typed, with the reason in the head and in the field's help, and again against the
    /// file when it is saved, where a rule added outside in the meantime is a clash.
    /// </summary>
    [AvaloniaFact]
    public async Task DraftIdIsCheckedWhileTypingAndAgainstTheFileWhenSaved()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;

            using(var window = new ViewHost(new RulesView { DataContext = model }, 1440, 900))
            {
                model.DuplicateRule("TEAM001");
                window.Pump();

                var page = Assert.IsType<RulePageViewModel>(model.CurrentPage);
                var field = Assert.IsType<TextBox>(window.Find<TextBox>(new VisibleControlNamed("Rule ID").Matches));

                Assert.True(field.IsFocused);
                Assert.Equal(page.Id, field.SelectedText);
                window.Type("team001");
                Assert.Equal("Save adds it to commitfence.json. Until then it checks nothing.", page.Head.HeadLine);
                Assert.Empty(page.Head.SaveBlockerText);
                Assert.Null(page.SaveTip);
                Assert.Null(window.Find<TextBlock>(new VisibleControlWithName("IdText").Matches));
                Assert.Contains("TEAM001 is taken by", page.Head.IdLine, StringComparison.Ordinal);
                Assert.Contains("TEAM001", AutomationProperties.GetHelpText(field), StringComparison.Ordinal);
                Assert.False(page.SaveCommand.CanExecute(null));
                Assert.True(field.IsFocused);

                page.Id = "";
                Assert.Equal("A rule needs an ID.", page.Head.IdLine);
                page.Id = "SEC 004";
                Assert.Equal("An ID uses letters, digits, - and _ only.", page.Head.IdLine);
                page.Id = "SEC/004";
                Assert.Equal("An ID uses letters, digits, - and _ only.", page.Head.IdLine);

                page.Id = "SEC_004-v2";
                Assert.True(page.SaveCommand.CanExecute(null));
                host.Service.CopyRule(host.SettingsPath, "TEAM002", "sec_004-v2");
                var before = host.SettingsBytes();

                page.SaveCommand.Execute(null);

                Assert.Same(page, model.CurrentPage);
                Assert.Equal("sec_004-v2 is taken by “Copy of Methods are documented”.", page.Head.IdLine);
                Assert.False(page.SaveCommand.CanExecute(null));
                Assert.Equal(before, host.SettingsBytes());

                page.Id = "SEC-005";
                page.SaveCommand.Execute(null);
                Assert.True(HasRuleWithId(host.StoredRules(), "SEC-005"));
                Assert.False(model.CurrentPage.IsDraft);
            }
        }
    }

    /// <summary>
    /// The counts and spoken names of the groups follow the filter and the search, and say whether a group is expanded.
    /// </summary>
    [AvaloniaFact]
    public async Task GroupCountsAndNamesFollowFilterAndSearch()
    {
        using(var host = new RulesHost(fileRules: new FileRule[] { RulesHost.ScopedRule() }))
        {
            await host.Loaded;
            var model = host.Model;
            var groups = model.Items.OfType<GroupHeadingViewModel>().ToList();

            Assert.Equal("Custom, 4 rules, expanded", groups[0].SpokenName);
            model.SelectedFilter = FilterSegments.OnlyFor(model.Filters, RuleFilter.Blocks);
            Assert.Equal("Custom, 1 of 4 rules shown, expanded", groups[0].SpokenName);
            Assert.Equal(".editorconfig, 1 of 1 rules shown, expanded", groups[1].SpokenName);
            model.SearchText = "IDE0055";
            Assert.Equal(0, groups[0].Count);
            Assert.Equal(1, groups[1].Count);
            Assert.Equal("Custom, 0 of 4 rules shown, expanded", groups[0].SpokenName);
            groups[1].Toggle();
            Assert.Equal(".editorconfig, 1 of 1 rules shown, collapsed", groups[1].SpokenName);
            groups[1].Toggle();
            Assert.Equal(".editorconfig, 1 of 1 rules shown, expanded", groups[1].SpokenName);
        }
    }

    /// <summary>
    /// An ID that is taken can be repaired from the field with Alt+Enter or from the link beside it, and the keyboard stays in the
    /// field with the caret at the end.
    /// </summary>
    [AvaloniaFact]
    public async Task TakenIdCanBeRepairedFromTheFieldOrLink()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;

            using(var window = new ViewHost(new RulesView { DataContext = model }, 1440, 900))
            {
                model.DuplicateRule("TEAM001");
                window.Pump();
                var page = model.CurrentPage;
                var field = window.Find<TextBox>(new VisibleControlWithName("IdBox").Matches);
                var fix = window.Find<Button>(new VisibleControlWithName("IdFix").Matches);

                Assert.Null(fix);

                page.Id = "TEAM001";
                window.Pump();
                Assert.True(host.Row("TEAM001").HasIdClash);
                Assert.Equal("Use TEAM005", page.Head.IdFixLabel);
                Assert.True(field.Focus(NavigationMethod.Tab));
                window.Press(PhysicalKey.Tab);
                fix = window.Find<Button>(new VisibleControlWithName("IdFix").Matches);
                Assert.True(fix.IsFocused);
                window.Press(PhysicalKey.Tab, RawInputModifiers.Shift);
                Assert.True(field.IsFocused);
                window.Press(PhysicalKey.Enter, RawInputModifiers.Alt);
                Assert.Equal("TEAM005", page.Id);
                Assert.False(host.Row("TEAM001").HasIdClash);
                Assert.True(field.IsFocused);
                Assert.Equal(page.Id.Length, field.CaretIndex);

                page.Id = "SEC 004";
                window.Pump();
                window.Press(PhysicalKey.Tab);
                window.Press(PhysicalKey.Space);
                Assert.Equal("SEC-004", page.Id);
                Assert.True(field.IsFocused);
            }
        }
    }

    /// <summary>
    /// A save refused for the ID puts the keyboard on the ID, Save rule says why and stays reachable, and once saved the ID is plain
    /// text that cannot be focused.
    /// </summary>
    [AvaloniaFact]
    public async Task RefusedSaveFocusesTheIdAndTheSavedIdIsPlainText()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;

            using(var window = new ViewHost(new RulesView { DataContext = model }, 1440, 900))
            {
                model.DuplicateRule("TEAM001");
                window.Pump();
                var page = model.CurrentPage;

                page.Id = string.Empty;
                var title = window.Find<TextBox>(new VisibleControlWithName("TitleBox").Matches);

                Assert.True(title.Focus(NavigationMethod.Tab));
                model.SaveOpenRule();
                var field = window.Find<TextBox>(new VisibleControlWithName("IdBox").Matches);

                Assert.True(field.IsFocused);
                var save = window.Find<Button>(new VisibleControlNamed("Save rule").Matches);
                var peer = ControlAutomationPeer.CreatePeerForElement(save);

                Assert.True(peer.IsEnabled());
                Assert.Equal("A rule needs an ID. Press Save rule to go there.", peer.GetHelpText());
                Assert.True(save.Focus(NavigationMethod.Tab));
                window.Pump();
                Assert.True(save.FindDescendantOfType<FocusRing>().IsVisible);
                window.Press(PhysicalKey.Space);
                Assert.True(field.IsFocused);

                page.Id = "SEC-004";
                model.SaveOpenRule();
                window.Pump();
                var label = window.Find<TextBlock>(new VisibleControlWithName("IdText").Matches);

                Assert.Equal("SEC-004", label.Text);
                Assert.False(label.Focusable);
                Assert.True(string.IsNullOrEmpty(AutomationProperties.GetHelpText(label)));
                Assert.Null(ToolTip.GetTip(label));
            }
        }
    }

    /// <summary>
    /// Duplicating a rule that is off makes a draft that writes nothing until saved, and then stands right after its source with the
    /// same effect, kind of code and conditions, still off.
    /// </summary>
    [AvaloniaFact]
    public async Task DuplicatingDisabledRulePreservesItsContentsAndPosition()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;
            var page = host.Open("TEAM003");
            var source = RuleWithId.In(host.StoredRules(), "TEAM003");
            var before = host.SettingsBytes();

            page.DuplicateRuleCommand.Execute(null);

            var copy = model.CurrentPage;

            Assert.NotNull(copy);
            Assert.True(copy.IsDraft);
            Assert.Equal("TEAM005", copy.Id);
            Assert.Equal("Copy of Classes are documented", copy.Title);
            Assert.Equal(before, host.SettingsBytes());

            copy.SaveCommand.Execute(null);

            var stored = host.StoredRules();

            Assert.Equal(_copyAfterTheThird, IdsOf(stored));
            var saved = RuleWithId.In(stored, "TEAM005");

            Assert.False(saved.Enabled);
            Assert.Equal(source.Severity, saved.Severity);
            Assert.Equal(source.ArtifactType, saved.ArtifactType);
            Assert.Equal(Conditions(source), Conditions(saved));
            Assert.NotNull(model.SelectedRule);
            Assert.Equal("TEAM005", model.SelectedRule.Id);
            var rowIds = host.RowIds();

            Assert.Equal("TEAM005", rowIds[rowIds.Count - 1]);
        }
    }

    /// <summary>
    /// Undo puts a removed rule back where it stood, as it was, and a second press changes nothing.
    /// </summary>
    [AvaloniaFact]
    public async Task UndoRestoresRemovedRuleAtItsOriginalIndex()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;
            var original = RuleWithId.In(host.StoredRules(), "TEAM002");

            model.RemoveRule("TEAM002");

            Assert.Equal(_withoutTheSecond, IdsOf(host.StoredRules()));
            Assert.True(model.Undo.IsShown);

            model.Undo.UndoCommand.Execute(null);

            var stored = host.StoredRules();

            Assert.Equal(_fourTeamRules, IdsOf(stored));
            var restored = RuleWithId.In(stored, "TEAM002");

            Assert.Equal(original.Title, restored.Title);
            Assert.Equal(original.Severity, restored.Severity);
            Assert.Equal(original.Message, restored.Message);
            Assert.Equal(original.Enabled, restored.Enabled);
            Assert.Equal(Conditions(original), Conditions(restored));
            Assert.False(model.Undo.IsShown);

            // the undo was used up: another press changes nothing
            var before = host.SettingsBytes();

            model.Undo.UndoCommand.Execute(null);
            Assert.Equal(before, host.SettingsBytes());
        }
    }

    /// <summary>
    /// New and Duplicate still propose an ID when a rule's ID ends in a number too long for any integer.
    /// </summary>
    [AvaloniaFact]
    public async Task NewAndDuplicateGoOnWhenARuleIdHasAVeryLongNumber()
    {
        var settings = SettingsText.Four.Replace("TEAM004", "TEAM99999999999999999999", StringComparison.Ordinal);

        using(var host = new RulesHost(settings))
        {
            await host.Loaded;

            host.Model.NewRule();

            Assert.NotNull(host.Model.CurrentPage);
            Assert.Equal("TEAM004", host.Model.CurrentPage.Id);

            host.Open("TEAM001").DuplicateRuleCommand.Execute(null);
            Assert.NotNull(host.Model.CurrentPage);
            Assert.Equal("TEAM004", host.Model.CurrentPage.Id);
        }
    }

    /// <summary>
    /// New never proposes an ID the file already has, whatever the length of the numbers in the IDs.
    /// </summary>
    [AvaloniaFact]
    public async Task NewNeverProposesAnIdThatExistsWhateverItsLength()
    {
        var settings = SettingsText.Four.Replace("TEAM004", "TEAM999999999999999", StringComparison.Ordinal).Replace("TEAM003", "TEAM1000000000000000", StringComparison.Ordinal);

        using(var host = new RulesHost(settings))
        {
            await host.Loaded;

            host.Model.NewRule();

            Assert.NotNull(host.Model.CurrentPage);
            Assert.Equal("TEAM1000000000000001", host.Model.CurrentPage.Id);
        }
    }

    /// <summary>
    /// Duplicate does not throw away a new rule that was begun: it says so, and once the draft is discarded it makes the copy.
    /// </summary>
    [AvaloniaFact]
    public async Task DuplicateKeepsANewRuleThatWasBegun()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            host.Model.NewRule();
            var begun = host.Model.CurrentPage;

            begun.Title = "Half written";

            host.Open("TEAM001").DuplicateRuleCommand.Execute(null);

            Assert.Same(begun, host.Model.CurrentPage);
            Assert.Equal(RulesViewModel.UnfinishedDraftText, host.Model.BannerText);

            host.Model.DiscardDraft();
            host.Open("TEAM001").DuplicateRuleCommand.Execute(null);

            Assert.NotNull(host.Model.CurrentPage);
            Assert.Equal("Copy of " + RuleWithId.In(host.StoredRules(), "TEAM001").Title, host.Model.CurrentPage.Title);
            Assert.Null(host.Model.BannerText);
        }
    }

    /// <summary>
    /// While the listing of .editorconfig is slow, the team's rules can be searched and opened, and the rules of the file join the
    /// list when it arrives without moving the open page.
    /// </summary>
    [AvaloniaFact]
    public async Task SlowFileListingLeavesTeamRulesUsable()
    {
        using(var gate = new ManualResetEventSlim())
        {
            var rule = RulesHost.FileRule(new FileRuleSample
            {
                Id = "CA1000",
                Title = "Do not declare static members on generic types",
                State = FileRuleState.On,
                Severity = Severity.Block,
                Line = 4
            });

            using(var host = new RulesHost(fileRules: new FileRule[] { rule }, prepare: new HeldFileListing(gate).Prepare))
            {
                var model = host.Model;

                try
                {
                    await Task.Run(new SemaphoreReleaseWait(host.Service.FileListingStarted).Run, TestContext.Current.CancellationToken);

                    Assert.False(model.FileRules.IsRead);

                    model.SearchText = "TEAM00";
                    var page = host.Open("TEAM002");

                    Assert.Equal(_fourTeamRules, host.RowIds());

                    gate.Set();
                    await host.Loaded;

                    Assert.True(model.FileRules.IsRead);
                    Assert.Equal(_fourTeamRules, host.RowIds());
                    model.SearchText = string.Empty;
                    Assert.Contains("CA1000", host.RowIds());
                    Assert.Same(page, model.CurrentPage);
                    Assert.NotNull(model.SelectedRule);
                    Assert.Equal("TEAM002", model.SelectedRule.Id);
                }
                finally
                {
                    gate.Set();
                }
            }
        }
    }

    private static List<string> Others(RulesHost host, string except)
    {
        var others = new List<string>();

        foreach(var rule in host.StoredRules())
        {
            if(string.CompareOrdinal(rule.Id, except) != 0)
                others.Add($"{rule.Id}|{rule.Enabled}|{rule.Severity}|{rule.Title}|{Conditions(rule)}");
        }

        return others;
    }

    private static string Conditions(RuleDefinition rule)
    {
        var where = string.Join(";", Descriptions(rule.Where));
        var require = string.Join(";", Descriptions(rule.Require));

        return $"{rule.ArtifactType}|{rule.Forbid}|{where}|{require}";
    }

    private static List<string> Descriptions(IReadOnlyList<RuleCondition> conditions)
    {
        var descriptions = new List<string>();

        foreach(var condition in conditions)
        {
            descriptions.Add(Describe(condition));
        }

        return descriptions;
    }

    private static string Describe(RuleCondition condition)
    {
        return $"{condition.PropertyName} {condition.Comparison} {string.Join(",", ValueTexts(condition.ExpectedValues))}";
    }

    private static List<string> ValueTexts(IReadOnlyList<PropertyValue> values)
    {
        var texts = new List<string>();

        foreach(var value in values)
        {
            texts.Add(value.ToString());
        }

        return texts;
    }

    private static List<string> IdsOf(IReadOnlyList<RuleDefinition> rules)
    {
        var ids = new List<string>();

        foreach(var rule in rules)
        {
            ids.Add(rule.Id);
        }

        return ids;
    }

    private static bool HasRuleWithId(IReadOnlyList<RuleDefinition> rules, string id)
    {
        foreach(var rule in rules)
        {
            if(string.CompareOrdinal(rule.Id, id) == 0)
                return true;
        }

        return false;
    }

    private static RuleCondition StoredConditionOn(IReadOnlyList<RuleCondition> conditions, string propertyName)
    {
        var matches = new List<RuleCondition>();

        foreach(var condition in conditions)
        {
            if(string.CompareOrdinal(condition.PropertyName, propertyName) == 0)
                matches.Add(condition);
        }

        return Assert.Single(matches);
    }

    private static ConditionViewModel EditedConditionOn(List<ConditionViewModel> conditions, string propertyName)
    {
        var matches = new List<ConditionViewModel>();

        foreach(var condition in conditions)
        {
            if(string.CompareOrdinal(condition.PropertyName, propertyName) == 0)
                matches.Add(condition);
        }

        return Assert.Single(matches);
    }

    private static List<string> ComparisonWords(IEnumerable<ConditionViewModel> conditions)
    {
        var words = new List<string>();

        foreach(var condition in conditions)
        {
            words.Add(condition.ComparisonWord);
        }

        return words;
    }

    private static EffectMenuEntry FirstEffectWith(IReadOnlyList<EffectMenuEntry> effects, Severity severity)
    {
        foreach(var entry in effects)
        {
            if(entry.Severity == severity)
                return entry;
        }

        throw new InvalidOperationException("The menu has no effect for " + severity + ".");
    }

    private static List<int> CountsOf(IReadOnlyList<FilterSegmentViewModel> segments)
    {
        var counts = new List<int>();

        foreach(var segment in segments)
        {
            counts.Add(segment.Count);
        }

        return counts;
    }
}