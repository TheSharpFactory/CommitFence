using System.Threading.Tasks;
using Avalonia.Styling;
using CF.App.Exemptions;
using CF.App.Shell;
using CF.Core.Code;
using CF.Core.Findings;

namespace CF.App.Tests.Support;

/// <summary>
/// The pictures of the Exemptions screen: the list, a place that is set aside on several lines, the list by rule, a rule chosen and
/// the narrowing of it on Rules, only the exemptions with no reason, and no exemption at all.
/// </summary>
internal static class ExemptionPictures
{
    public static async Task SaveAsync(string folder, string theme)
    {
        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = SettingsText.Exempted,
            FileRules = new FileRule[]
            {
                RulesHost.FileRule(new FileRuleSample
                {
                    Id = "CA1822",
                    Title = "Mark members as static",
                    State = FileRuleState.On,
                    Severity = Severity.Warn,
                    Line = 8,
                    Setting = "warning"
                }),
                RulesHost.FileRule(new FileRuleSample
                {
                    Id = "IDE0055",
                    Title = "Fix formatting",
                    State = FileRuleState.On,
                    Severity = Severity.Block,
                    Line = 14
                }),
                RulesHost.FileRule(new FileRuleSample
                {
                    Id = "CA1051",
                    Title = "Do not declare visible instance fields",
                    State = FileRuleState.On,
                    Severity = Severity.Warn,
                    Line = 20,
                    Setting = "warning"
                }),
                RulesHost.FileRule(new FileRuleSample
                {
                    Id = "IDE0051",
                    Title = "Remove unused private members",
                    State = FileRuleState.On,
                    Severity = Severity.Warn,
                    Line = 26,
                    Setting = "warning"
                })
            }
        }))
        {
            var window = new MainWindow
            {
                DataContext = shell.Model,
                Width = 1440,
                Height = 900,
                RequestedThemeVariant = ThemeVariant.Dark
            };

            using(var host = new ViewHost(window))
            {
                var model = shell.Model.Exemptions;

                shell.Model.CurrentScreen = Screen.Exemptions;
                await model.ScanAsync();
                host.ClearFocus();
                host.Pump();
                host.Save(folder, $"exemptions-{theme}-1440.png");

                var merged = FirstMergedRow(model);

                merged.IsOpen = true;
                host.Save(folder, $"exemptions-merged-{theme}-1440.png");
                merged.IsOpen = false;

                window.Width = 760;
                window.Height = 1300;
                host.Pump();
                host.Save(folder, $"exemptions-{theme}-760.png");
                model.TogglePanelCommand.Execute(null);
                host.Save(folder, $"exemptions-by-rule-{theme}-760.png");
                model.TogglePanelCommand.Execute(null);
                window.Width = 1440;
                window.Height = 900;

                // a rule chosen, then "Narrow the rule" on Rules
                RuleRowOf(model, "TEAM001").ChooseCommand.Execute(null);
                host.Pump();
                host.Save(folder, $"exemptions-rule-{theme}-1440.png");
                model.Chosen.ActCommand.Execute(null);
                host.Pump();
                host.Save(folder, $"exemptions-narrow-landing-{theme}-1440.png");
                shell.Model.Rules.CurrentPage.BackToOriginCommand.Execute(null);
                await model.ScanAsync();

                // only the exemptions with no reason, then a commit with none and a scan that failed
                model.ShowWithoutReasonCommand.Execute(null);
                host.Pump();
                host.Save(folder, $"exemptions-trouble-{theme}-1440.png");
                shell.Exemptions.Answer = ExemptionSamples.None;
                await model.ScanAsync();
                host.Pump();
                host.Save(folder, $"exemptions-empty-{theme}-1440.png");
            }
        }
    }

    private static ExemptionRowViewModel FirstMergedRow(ExemptionsViewModel model)
    {
        foreach(var item in model.Items)
        {
            if(item is ExemptionFileViewModel file)
                return SingleMergedRowOf(file);
        }

        return null;
    }

    private static ExemptionRowViewModel SingleMergedRowOf(ExemptionFileViewModel file)
    {
        foreach(var row in file.Rows)
        {
            if(row.HasMultipleLines)
                return row;
        }

        return null;
    }

    private static ExemptionRuleRowViewModel RuleRowOf(ExemptionsViewModel model, string ruleId)
    {
        foreach(var row in model.RuleRows)
        {
            if(string.CompareOrdinal(row.RuleId, ruleId) == 0)
                return row;
        }

        return null;
    }
}