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
    private static readonly string[] _boundWords = { "is at least" };
    private static readonly string[] _parameterBounds = { "parameterCount is at least 1", "parameterCount is at most 5" };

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

            var stored = host.StoredRules().Single(rule => rule.Id == "TEAM002");

            Assert.False(stored.Enabled);
            Assert.Equal(Severity.Warn, stored.Severity);
            Assert.False(row.IsOn);
            Assert.False(page.IsOn);

            page.SelectedEffect = page.Effects.First(entry => entry.Severity == Severity.Block);

            stored = host.StoredRules().Single(rule => rule.Id == "TEAM002");
            Assert.Equal(Severity.Block, stored.Severity);
            Assert.False(stored.Enabled);
            Assert.Equal(Severity.Block, row.Severity);
            Assert.Equal(Severity.Block, page.Severity);
            Assert.False(row.IsOn);
            Assert.False(page.IsDirty);
            Assert.Equal(othersBefore, Others(host, "TEAM002"));
        }
    }

    [AvaloniaFact]
    public async Task EditingTheTitleKeepsComparisonsThePickerDoesNotOffer()
    {
        const string settings = /*lang=json,strict*/ """
            {"rules":[{"id":"R","language":"csharp","for":"method","severity":"warn","title":"Original title",
                "where":{"name":{"not":["Run"]}},
                "require":{"parameterCount":{"atLeast":1,"atMost":5}}}]}
            """;

        using(var host = new RulesHost(settings))
        {
            await host.Loaded;
            var page = host.Open("R");

            Assert.Equal("is none of", Assert.Single(page.WhereFlow.OfType<ConditionViewModel>()).ComparisonWord);
            Assert.Equal(_boundWords, page.RequireFlow.Select(condition => condition.ComparisonWord));
            Assert.True(Assert.Single(page.RequireFlow).IsRange);
            page.Title = "New title";
            Assert.True(page.SaveCommand.CanExecute(null));
            page.SaveCommand.Execute(null);

            var rule = Assert.Single(host.StoredRules());

            Assert.Equal("New title", rule.Title);
            Assert.Equal("name is none of Run", RuleSentence.Condition(Assert.Single(rule.Where)));
            Assert.Equal(_parameterBounds, rule.Require.Select(RuleSentence.Condition));
        }
    }

    [AvaloniaFact]
    public async Task RuleEditorSavesTypedConditionsAndDiscardsPendingChanges()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM001");
            var first = page.WhereFlow.OfType<ConditionViewModel>().First();

            first.OpenPropertyPicker(false);
            first.PropertyPicker.ChooseCommand.Execute(first.PropertyPicker.Items.OfType<PickerEntryViewModel>().First(entry => entry.Key == "lines"));
            first.SetIsOneOf(true);
            first.SetValues(new[] { "10", "20" });

            Assert.True(page.IsDirty);
            Assert.True(page.SaveCommand.CanExecute(null));
            page.SaveCommand.Execute(null);

            Assert.False(page.IsDirty);
            var stored = host.StoredRules().Single(rule => rule.Id == "TEAM001");
            var lines = stored.Where.Single(condition => condition.PropertyName == "lines");

            Assert.Equal(Comparison.IsOneOf, lines.Comparison);
            Assert.Equal(new[] { "10", "20" }, lines.ExpectedValues.Select(value => value.ToString()));
            Assert.Equal("True", stored.Where.Single(condition => condition.PropertyName == "bodyFitsOnOneLine").ExpectedValues.Single().ToString(), ignoreCase: true);
            Assert.Equal("False", stored.Require.Single(condition => condition.PropertyName == "braces").ExpectedValues.Single().ToString(), ignoreCase: true);

            // an edit that is not finished: Save is off, and leaving the rule and coming back finds the edit still there
            page.Edits.AddCondition();
            Assert.True(page.IsDirty);
            Assert.False(page.SaveCommand.CanExecute(null));
            host.Model.SelectedItem = host.Row("TEAM002");
            host.Model.SelectedItem = host.Row("TEAM001");
            Assert.Same(page, host.Model.CurrentPage);
            Assert.True(page.IsDirty);
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Equal(3, page.WhereFlow.OfType<ConditionViewModel>().Count());

            page.DiscardCommand.Execute(null);

            Assert.False(page.IsDirty);
            var conditions = page.WhereFlow.OfType<ConditionViewModel>().ToList();

            Assert.Equal(2, conditions.Count);
            var restored = conditions.Single(condition => condition.PropertyName == "lines");

            Assert.True(restored.IsOneOf);
            Assert.Equal(new[] { "10", "20" }, restored.Values);
        }
    }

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
            Assert.Equal(new[] { "TEAM001", "TEAM002", "TEAM003", "TEAM004" }, host.RowIds());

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
            Assert.Equal(new[] { "TEAM002", "TEAM003", "TEAM004" }, host.RowIds());
        }
    }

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

    [AvaloniaFact]
    public async Task RejectedEditKeepsDraftAndOriginalSettings()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM001");
            var before = host.SettingsBytes();

            page.OpenArtifactPicker(false);
            page.ArtifactPicker.ChooseCommand.Execute(page.ArtifactPicker.Items.OfType<PickerEntryViewModel>().First(entry => entry.Key == "method"));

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
            page.ArtifactPicker.ChooseCommand.Execute(page.ArtifactPicker.Items.OfType<PickerEntryViewModel>().First(entry => entry.Key == "class"));
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Equal(4, host.StoredRules().Count);

            page.RequireFlow[0].SetProperty("documentationPresent");
            Assert.True(page.SaveCommand.CanExecute(null));
            page.SaveCommand.Execute(null);

            var stored = host.StoredRules();

            Assert.Equal(new[] { "TEAM001", "TEAM002", "TEAM003", "TEAM004", "TEAM005" }, stored.Select(rule => rule.Id));
            var added = stored[^1];

            Assert.Equal("Classes are documented too", added.Title);
            Assert.Equal("class", added.ArtifactType);
            Assert.Equal("documentationPresent", Assert.Single(added.Require).PropertyName);
            Assert.False(model.IsDraftOpen);
            Assert.Equal("TEAM005", model.SelectedRule?.Id);
            Assert.False(model.CurrentPage.IsDirty);
        }
    }

    [AvaloniaFact]
    public async Task DraftStaysFirstAndDoesNotCountUnderAnyFilterOrSearch()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;
            var previous = model.SelectedItem;
            var counts = model.Filters.Select(filter => filter.Count).ToArray();
            var custom = model.Items.OfType<GroupHeadingViewModel>().First();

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
                Assert.Equal(counts, model.Filters.Select(segment => segment.Count));
            }

            model.SearchText = "";
            model.SelectedFilter = model.Filters[0];
            model.DiscardDraft();
            Assert.DoesNotContain(draft, model.Items);
            Assert.Same(previous, model.SelectedItem);
        }
    }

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
                var field = Assert.IsType<TextBox>(window.Find<TextBox>(box => AutomationProperties.GetName(box) == "Rule ID" && box.IsEffectivelyVisible));

                Assert.True(field.IsFocused);
                Assert.Equal(page.Id, field.SelectedText);
                window.Type("team001");
                Assert.Equal("Save adds it to commitfence.json. Until then it checks nothing.", page.Head.HeadLine);
                Assert.Empty(page.Head.SaveBlockerText);
                Assert.Null(page.SaveTip);
                Assert.Null(window.Find<TextBlock>(text => text.Name == "IdText" && text.IsEffectivelyVisible));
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
                Assert.Contains(host.StoredRules(), rule => rule.Id == "SEC-005");
                Assert.False(model.CurrentPage.IsDraft);
            }
        }
    }

    [AvaloniaFact]
    public async Task GroupCountsAndNamesFollowFilterAndSearch()
    {
        using(var host = new RulesHost(fileRules: new FileRule[] { RulesHost.ScopedRule() }))
        {
            await host.Loaded;
            var model = host.Model;
            var groups = model.Items.OfType<GroupHeadingViewModel>().ToList();

            Assert.Equal("Custom, 4 rules, expanded", groups[0].SpokenName);
            model.SelectedFilter = model.Filters.Single(filter => filter.Filter == RuleFilter.Blocks);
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
                var field = window.Find<TextBox>(box => box.Name == "IdBox" && box.IsEffectivelyVisible);
                var fix = window.Find<Button>(button => button.Name == "IdFix" && button.IsEffectivelyVisible);

                Assert.Null(fix);

                page.Id = "TEAM001";
                window.Pump();
                Assert.True(host.Row("TEAM001").HasIdClash);
                Assert.Equal("Use TEAM005", page.Head.IdFixLabel);
                Assert.True(field.Focus(NavigationMethod.Tab));
                window.Press(PhysicalKey.Tab);
                fix = window.Find<Button>(button => button.Name == "IdFix" && button.IsEffectivelyVisible);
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
                var title = window.Find<TextBox>(box => box.Name == "TitleBox" && box.IsEffectivelyVisible);

                Assert.True(title.Focus(NavigationMethod.Tab));
                model.SaveOpenRule();
                var field = window.Find<TextBox>(box => box.Name == "IdBox" && box.IsEffectivelyVisible);

                Assert.True(field.IsFocused);
                var save = window.Find<Button>(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == "Save rule");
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
                var label = window.Find<TextBlock>(text => text.Name == "IdText" && text.IsEffectivelyVisible);

                Assert.Equal("SEC-004", label.Text);
                Assert.False(label.Focusable);
                Assert.True(string.IsNullOrEmpty(AutomationProperties.GetHelpText(label)));
                Assert.Null(ToolTip.GetTip(label));
            }
        }
    }

    [AvaloniaFact]
    public async Task DuplicatingDisabledRulePreservesItsContentsAndPosition()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;
            var page = host.Open("TEAM003");
            var source = host.StoredRules().Single(rule => rule.Id == "TEAM003");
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

            Assert.Equal(new[] { "TEAM001", "TEAM002", "TEAM003", "TEAM005", "TEAM004" }, stored.Select(rule => rule.Id));
            var saved = stored.Single(rule => rule.Id == "TEAM005");

            Assert.False(saved.Enabled);
            Assert.Equal(source.Severity, saved.Severity);
            Assert.Equal(source.ArtifactType, saved.ArtifactType);
            Assert.Equal(Conditions(source), Conditions(saved));
            Assert.Equal("TEAM005", model.SelectedRule?.Id);
            Assert.Equal("TEAM005", host.RowIds()[^1]);
        }
    }

    [AvaloniaFact]
    public async Task UndoRestoresRemovedRuleAtItsOriginalIndex()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var model = host.Model;
            var original = host.StoredRules().Single(rule => rule.Id == "TEAM002");

            model.RemoveRule("TEAM002");

            Assert.Equal(new[] { "TEAM001", "TEAM003", "TEAM004" }, host.StoredRules().Select(rule => rule.Id));
            Assert.True(model.Undo.IsShown);

            model.Undo.UndoCommand.Execute(null);

            var stored = host.StoredRules();

            Assert.Equal(new[] { "TEAM001", "TEAM002", "TEAM003", "TEAM004" }, stored.Select(rule => rule.Id));
            var restored = stored.Single(rule => rule.Id == "TEAM002");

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

    [AvaloniaFact]
    public async Task NewAndDuplicateGoOnWhenARuleIdHasAVeryLongNumber()
    {
        var settings = SettingsText.Four.Replace("TEAM004", "TEAM99999999999999999999", StringComparison.Ordinal);

        using(var host = new RulesHost(settings))
        {
            await host.Loaded;

            host.Model.NewRule();

            Assert.Equal("TEAM004", host.Model.CurrentPage?.Id);

            host.Open("TEAM001").DuplicateRuleCommand.Execute(null);
            Assert.Equal("TEAM004", host.Model.CurrentPage?.Id);
        }
    }

    [AvaloniaFact]
    public async Task NewNeverProposesAnIdThatExistsWhateverItsLength()
    {
        var settings = SettingsText.Four.Replace("TEAM004", "TEAM999999999999999", StringComparison.Ordinal).Replace("TEAM003", "TEAM1000000000000000", StringComparison.Ordinal);

        using(var host = new RulesHost(settings))
        {
            await host.Loaded;

            host.Model.NewRule();

            Assert.Equal("TEAM1000000000000001", host.Model.CurrentPage?.Id);
        }
    }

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

            Assert.Equal("Copy of " + host.StoredRules().Single(rule => rule.Id == "TEAM001").Title, host.Model.CurrentPage?.Title);
            Assert.Null(host.Model.BannerText);
        }
    }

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

            using(var host = new RulesHost(fileRules: new[] { rule }, prepare: service => service.FileListingGate = gate))
            {
                var model = host.Model;

                try
                {
                    await Task.Run(() => host.Service.FileListingStarted.Wait(TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);

                    Assert.False(model.FileRules.IsRead);

                    model.SearchText = "TEAM00";
                    var page = host.Open("TEAM002");

                    Assert.Equal(new[] { "TEAM001", "TEAM002", "TEAM003", "TEAM004" }, host.RowIds());

                    gate.Set();
                    await host.Loaded;

                    Assert.True(model.FileRules.IsRead);
                    Assert.Equal(new[] { "TEAM001", "TEAM002", "TEAM003", "TEAM004" }, host.RowIds());
                    model.SearchText = string.Empty;
                    Assert.Contains("CA1000", host.RowIds());
                    Assert.Same(page, model.CurrentPage);
                    Assert.Equal("TEAM002", model.SelectedRule?.Id);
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
        return host.StoredRules().Where(rule => rule.Id != except).Select(rule => $"{rule.Id}|{rule.Enabled}|{rule.Severity}|{rule.Title}|{Conditions(rule)}").ToList();
    }

    private static string Conditions(RuleDefinition rule)
    {
        var where = string.Join(";", rule.Where.Select(Describe));
        var require = string.Join(";", rule.Require.Select(Describe));

        return $"{rule.ArtifactType}|{rule.Forbid}|{where}|{require}";
    }

    private static string Describe(RuleCondition condition)
    {
        return $"{condition.PropertyName} {condition.Comparison} {string.Join(",", condition.ExpectedValues.Select(value => value.ToString()))}";
    }
}