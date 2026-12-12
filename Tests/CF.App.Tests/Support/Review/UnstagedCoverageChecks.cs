using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Tests.Support.Screens;
using Xunit;
using static CF.App.Tests.Support.Review.UnstagedLayoutSamples;
using static CF.App.Tests.Support.Screens.LayoutPlaces;
using static CF.App.Tests.Support.Screens.LayoutText;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// What the unstaged review page shows of the files it covered: the words of a file not checked, its rows and where the counts stand.
/// </summary>
internal static class UnstagedCoverageChecks
{
    /// <summary>
    /// The words of a file the review could not check: no "Not judged" or "Not reviewed" on the page; the reason's heading says
    /// "Could not be checked" and its body is the sentence, in the body face, not in the code box.
    /// </summary>
    public static void AssertCoverageWords(ViewHost window)
    {
        Assert.Empty(window.FindAll<TextBlock>(new VisibleTextEqual("Not judged").Matches));
        Assert.Empty(window.FindAll<TextBlock>(new VisibleTextEqual("Not reviewed").Matches));
        Assert.Single(window.FindAll<TextBlock>(new VisibleTextEqual("Could not be checked").Matches));

        var prose = Assert.IsType<SelectableTextBlock>(Assert.Single(window.FindAll<Control>(new VisibleControlWithClass("reasonprose").Matches)));
        var code = (FontFamily)prose.FindResource("code-font");

        Assert.Equal(RecoverySentence, prose.Text);
        Assert.NotEqual(code, prose.FontFamily);
        Assert.Same(prose.FindResource("type-body"), prose.Theme);
        AssertWhole(prose);
        foreach(var shown in window.FindAll<SelectableTextBlock>(IsVisible))
        {
            if(!ReferenceEquals(shown, prose))
                Assert.DoesNotContain("changed while the review read it", shown.Text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The Ledger row says "Not checked", its tooltip is the sentence of its reason and its name says it could not be checked; the
    /// counts and the notes of the rows stand at one place.
    /// </summary>
    public static void AssertCoverageRows(ViewHost window)
    {
        var ledgerRow = Assert.Single(window.FindAll<FileRow>(new PanelFileRow(Ledger).Matches));
        var note = Assert.IsType<TextBlock>(Assert.Single(VisibleWithClassIn(ledgerRow, "notreviewed")));
        var file = Assert.IsType<PanelFileViewModel>(ledgerRow.DataContext);

        Assert.Equal("Not checked", note.Text);
        Assert.Equal(RecoverySentence, ToolTip.GetTip(note));
        Assert.Contains("could not be checked", file.SpokenName, StringComparison.Ordinal);
        Assert.NotEmpty(window.FindAll<Control>(new VisibleControlNamed(file.SpokenName).Matches));
        Assert.Empty(window.FindAll<TextBlock>(new VisibleTextEqual("Not reviewed").Matches));
        AssertPanelRowsAligned(window);
    }

    /// <summary>
    /// In one pane the result's files are one folded line right under the verdict's facts, 20 under them and above the reasons; it is
    /// the only list of files on the page. From 1304 wide the side panel is that list.
    /// </summary>
    public static void AssertEarlyFiles(ViewHost window, ReviewViewModel model)
    {
        var shown = window.FindAll<FilesPanel>(ShowsResultFiles);
        var files = Assert.Single(shown);

        if(!model.Pane.IsOnePane)
        {
            Assert.Equal("SidePanel", files.Name);
            return;
        }

        var reasons = Assert.Single(window.FindAll<TextBlock>(new VisibleTextEqual(model.Reasons.Line).Matches));
        var facts = FactsRow(window, model);

        Assert.Contains("inline-result", files.Classes);
        Assert.False(model.Pane.IsListed);
        Assert.True(BottomOf(files, window) <= TopOf(reasons, window));
        Assert.Equal(20, TopOf(files, window) - BottomOf(facts, window), 1);
    }

    public static bool ShowsResultFiles(FilesPanel panel)
    {
        if(!panel.IsEffectivelyVisible)
            return false;

        foreach(var part in VisibleWithClassIn(panel, "result-files"))
        {
            if(part.Bounds.Height > 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The row of facts of the verdict in the head of the rows.
    /// </summary>
    private static ItemsControl FactsRow(ViewHost window, ReviewViewModel model)
    {
        foreach(var items in window.FindAll<ItemsControl>(IsVisible))
        {
            if(ReferenceEquals(items.ItemsSource, model.Verdict.Facts) && items.Bounds.Height > 0)
                return items;
        }

        throw new InvalidOperationException("The verdict shows no facts.");
    }

    /// <summary>
    /// The block mark of the new Invoice and of Refund at the same x in the main list and in the panel, and the right edge of the
    /// Ledger row's "Not checked" at the right edge of Invoice's "new". In one pane the lines are scrolled into view, then the page is
    /// put back at its top and the panel is opened for the check and folded again.
    /// </summary>
    public static void AssertCountsAligned(ViewHost window, ReviewViewModel model)
    {
        var view = Assert.IsType<ReviewView>(window.Window.Content);
        var rows = view.FindControl<ItemsControl>("Rows");
        var invoiceMark = LineBlockMarkX(window, rows, Invoice);
        var refundMark = LineBlockMarkX(window, rows, Refund);

        Assert.Equal(invoiceMark, refundMark, 0.5);

        ViewHost.FirstScrollViewerIn(rows).Offset = new Vector(0, 0);
        window.Pump();

        // in one pane the result's files are listed, once shown, right under the verdict, in the head of the page
        var onePane = model.Pane.IsOnePane;

        if(onePane)
        {
            model.Pane.ToggleCommand.Execute(null);
            window.Pump();
        }

        AssertPanelRowsAligned(window);
        if(onePane)
            model.Pane.ToggleCommand.Execute(null);

        window.Pump();
    }

    private static void AssertPanelRowsAligned(ViewHost window)
    {
        var invoiceRow = Assert.Single(window.FindAll<FileRow>(new PanelFileRow(Invoice).Matches));
        var refundRow = Assert.Single(window.FindAll<FileRow>(new PanelFileRow(Refund).Matches));
        var ledgerRow = Assert.Single(window.FindAll<FileRow>(new PanelFileRow(Ledger).Matches));

        Assert.Equal(BlockMarkX(invoiceRow, "rowcounts", window), BlockMarkX(refundRow, "rowcounts", window), 0.5);

        var newNote = Assert.Single(VisibleWithClassIn(invoiceRow, "newnote"));
        var notReviewed = Assert.Single(VisibleWithClassIn(ledgerRow, "notreviewed"));

        Assert.Equal(RightOf(newNote, window), RightOf(notReviewed, window), 0.5);
    }

    /// <summary>
    /// Brings the line of a file in the main list into view, then gives the x of the block mark among its counts.
    /// </summary>
    private static double LineBlockMarkX(ViewHost window, ItemsControl rows, string path)
    {
        foreach(var item in rows.Items)
        {
            var group = item as FileGroupViewModel;

            if(group != null && string.CompareOrdinal(group.Path, path) == 0)
                rows.ScrollIntoView(group);
        }

        window.Pump();

        var line = Assert.Single(window.FindAll<Button>(new ResultFileLine(path).Matches));

        return BlockMarkX(line, "linecounts", window);
    }

    private static double BlockMarkX(Control row, string countsClass, ViewHost window)
    {
        foreach(var counts in VisibleWithClassIn(row, countsClass))
        {
            foreach(var mark in DescendantsOf<EffectMark>(counts))
            {
                if(mark.Kind == EffectKind.Block && mark.IsEffectivelyVisible)
                    return LeftOf(mark, window);
            }
        }

        throw new InvalidOperationException("The row shows no block mark among its counts.");
    }
}