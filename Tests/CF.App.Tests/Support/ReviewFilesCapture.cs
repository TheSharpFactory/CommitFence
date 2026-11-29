using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using CF.App.Review;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.App.Tests.Support;

/// <summary>
/// The pictures of the Files panel of the Review screen in one theme: a blocked review with its files closed, focused and open,
/// and a clean one over a long list of files.
/// </summary>
internal sealed class ReviewFilesCapture
{
    private static readonly string[] _folders =
    new string[] {
        "src/Billing/", "src/Billing/Invoices/", "src/Customers/", "src/Orders/", "src/Payments/",
        "src/Payments/Refunds/", "src/Shipping/", "tests/Billing/", "tests/Orders/", "tests/Payments/"
    };

    private static readonly string[] _names =
    new string[] {
        "Address", "Ledger", "LineItem", "Mapper", "Options", "Policy", "Query", "Repository", "Request", "Result", "Service", "Status"
    };

    private readonly string _folder;
    private readonly string _theme;
    private readonly ShellHost _shell;
    private readonly ViewHost _host;
    private readonly ReviewViewModel _model;
    private readonly List<Coverage> _clean = CleanFiles();

    public ReviewFilesCapture(string folder, string theme, ShellHost shell, ViewHost host)
    {
        _folder = folder;
        _theme = theme;
        _shell = shell;
        _host = host;
        _model = shell.Model.Review;
    }

    /// <summary>
    /// Saves a blocked review: its files closed, one focused, one open and filtered, and the open file at 900 wide.
    /// </summary>
    public async Task SavePanelAsync()
    {
        var gateway = "src/Billing/PaymentGateway.cs";
        var totals = "src/Billing/InvoiceTotals.cs";
        var findings = new List<Finding>
        {
            Samples.Finding(new FindingSample
            {
                File = gateway,
                Line = 24,
                RuleId = "TEAM001",
                Severity = Severity.Block,
                Message = "No braces around a single-line if"
            }),
            Samples.Finding(new FindingSample
            {
                File = gateway,
                Line = 41,
                RuleId = "TEAM002",
                Severity = Severity.Warn,
                Message = "Methods are documented"
            }),
            Samples.Finding(new FindingSample
            {
                File = totals,
                Line = 12,
                RuleId = "TEAM002",
                Severity = Severity.Warn,
                Message = "Methods are documented"
            })
        };
        var source = string.Join('\n', Enumerable.Repeat("", 20)) + """

            /// <summary>Charges the order's total with the card on file.</summary>
            public async Task<Receipt> ChargeAsync(Order order)
            {
                if(order.Total > 0) { await ChargeAsync(order.Card); }
                return Receipt.For(order);
            }
            """;

        var coverage = new List<Coverage>(_clean);

        coverage.Add(Samples.Reviewed(gateway));
        coverage.Add(Samples.Reviewed(totals));

        var blocked = Samples.Result(new ResultSample
        {
            Outcome = ReviewOutcome.Blocked,
            Findings = findings,
            Coverage = coverage,
            Sources = new Dictionary<string, string>(StringComparer.Ordinal) { [gateway] = source }
        });

        _shell.Review.Result = new FixedReviewResult(blocked).Answer;
        await _model.RunCommand.ExecuteAsync(null);

        foreach(var file in _model.FileGroups)
        {
            file.IsOpen = file.Path == gateway;

            foreach(var finding in file.Findings)
            {
                finding.IsOpen = file.Path == gateway && finding.IsBlock;
            }
        }

        _host.Save(_folder, $"review-filesclosed-{_theme}-1440.png");
        FindButton(_host).Focus(NavigationMethod.Tab);
        _host.Save(_folder, $"review-filesfocus-{_theme}-1440.png");

        _host.Press(PhysicalKey.Space);
        _host.ClearFocus();
        _host.Pump();
        _host.Save(_folder, $"review-filesopen-{_theme}-1440.png");

        var filter = _host.Find<TextBox>(new VisibleControlWithName("Filter").Matches);

        filter.Focus(NavigationMethod.Tab);
        _model.Panel.Clean.FilterText = "Refunds";
        _host.Pump();
        _host.Save(_folder, $"review-fileskeys-{_theme}-1440.png");

        _model.Panel.Clean.FilterText = string.Empty;
        _host.ClearFocus();
        _host.Window.Width = 900;
        _host.Pump();
        _model.Pane.IsOpen = true;

        var rows = _host.Find<ReviewView>(ShownControl.Matches).FindControl<ItemsControl>("Rows");
        var tail = IndexOfTail(_model.Items);

        rows.ScrollIntoView(tail);
        _host.Pump();

        // the row of the result holds the one inline result
        var panel = InlineResultPanels((Control)rows.ContainerFromIndex(tail), false)[0];
        var page = panel.FindAncestorOfType<ScrollViewer>();
        var position = panel.TranslatePoint(default, page).Value.Y;

        page.Offset = new Vector(0, Math.Max(0, page.Offset.Y + position - 24));
        _host.Save(_folder, $"review-filesopen-{_theme}-900.png");
    }

    /// <summary>
    /// Saves a clean review over the long list of files: closed, focused, open, and open at 900 wide.
    /// </summary>
    public async Task SaveCleanPageAsync()
    {
        _host.Window.Width = 1440;
        _shell.Review.Result = new FixedReviewResult(Samples.Result(new ResultSample { Outcome = ReviewOutcome.Clean, Coverage = _clean })).Answer;
        await _model.RunCommand.ExecuteAsync(null);
        _host.Pump();

        var rows = _host.Find<ReviewView>(ShownControl.Matches).FindControl<ItemsControl>("Rows");
        var page = ViewHost.FirstScrollViewerIn(rows);

        page.ScrollToHome();
        _host.Save(_folder, $"review-cleanclosed-{_theme}-1440.png");

        page.ScrollToEnd();
        _host.Pump();
        FindButton(_host).Focus(NavigationMethod.Tab);
        _host.Save(_folder, $"review-cleanfocus-{_theme}-1440.png");

        _host.Press(PhysicalKey.Enter);
        _host.Pump();
        _host.Find<ScrollViewer>(new VisibleControlWithName("CleanScroller").Matches).Focus(NavigationMethod.Tab);
        _host.Save(_folder, $"review-cleanopen-{_theme}-1440.png");

        _host.Window.Width = 900;
        _host.Pump();
        var panel = InlineResultPanels(rows, true)[0];
        var position = panel.TranslatePoint(default, page).Value.Y;

        page.Offset = new Vector(0, Math.Max(0, page.Offset.Y + position - 24));
        _host.Pump();
        _host.Save(_folder, $"review-cleanopen-{_theme}-900.png");
    }

    private static List<Coverage> CleanFiles()
    {
        var clean = new List<Coverage>();

        for(var i = 0; i < 60; i++)
        {
            var directory = _folders[i % _folders.Length];
            var name = _names[((i / _folders.Length) + i) % _names.Length];

            clean.Add(Samples.Reviewed(directory + name + (directory.StartsWith("tests/", StringComparison.Ordinal) ? "Tests.cs" : ".cs")));
        }

        return clean;
    }

    private static int IndexOfTail(ObservableCollection<ReviewListItemViewModel> items)
    {
        for(var i = 0; i < items.Count; i++)
        {
            if(items[i] is ReviewTailViewModel)
                return i;
        }

        return -1;
    }

    private static List<FilesPanel> InlineResultPanels(Visual within, bool shownOnly)
    {
        var panels = new List<FilesPanel>();

        foreach(var visual in within.GetVisualDescendants())
        {
            if(visual is FilesPanel panel && panel.Classes.Contains("inline-result") && (!shownOnly || panel.IsEffectivelyVisible))
                panels.Add(panel);
        }

        return panels;
    }

    private static ToggleButton FindButton(ViewHost host)
    {
        return host.Find<ToggleButton>(new VisibleControlWithClass("disclosure").Matches);
    }
}