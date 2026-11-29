using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using CF.App.Parts;
using CF.App.Tests.Support;
using CF.Core.Texts;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The lines of a file, as the file rule's page and the screens that quote a file show them.
/// </summary>
public sealed class FileLinesTests
{
    /// <summary>
    /// A long line wraps with its rest set four characters right of its own indent, nothing is cut, and a short line stays whole.
    /// </summary>
    [AvaloniaFact]
    public void FileLinesWrapWithTheirRestSetInFourCharacters()
    {
        var lines = new FileLines
        {
            ItemsSource = new List<FileLineViewModel>
            {
                new FileLineViewModel { Number = 12, Text = "    var total = first + second + third + fourth + fifth + sixth + seventh + eighth + ninth + tenth;", IsPresent = true, IsCurrent = true },
                new FileLineViewModel { Number = 13, Text = "}", IsPresent = true }
            },
            NumberWidth = 44,
            NumberGap = 14
        };

        using(var host = new ViewHost(lines, 360, 300))
        {
            var rows = host.FindAll<HangingText>(IsAnyRow);

            Assert.Equal(2, rows.Count);

            var text = TextOf(rows[0].Inlines);
            var wrapped = TextPieces.PiecesOf(text, '\n');

            // it wrapped, nothing was cut, and every row after the first starts 4 characters right of the line's own indent
            Assert.True(wrapped.Count > 1);

            for(var i = 1; i < wrapped.Count; i++)
            {
                Assert.StartsWith(new string(' ', 8), wrapped[i], StringComparison.Ordinal);
            }

            Assert.Equal(rows[0].Line.Replace(" ", string.Empty, StringComparison.Ordinal), string.Concat(wrapped).Replace(" ", string.Empty, StringComparison.Ordinal));
            Assert.Equal("}", TextOf(rows[1].Inlines));
        }
    }

    /// <summary>
    /// A code token wider than the preview wraps before the preview's edge and keeps every character.
    /// </summary>
    [AvaloniaFact]
    public void AnOversizedCodeTokenWrapsBeforeThePreviewEdge()
    {
        var token = string.Concat(Enumerable.Repeat("long-path-segment-", 8)) + "end";
        var lines = new FileLines
        {
            ItemsSource = new List<FileLineViewModel> { new FileLineViewModel { Number = 1, Text = token, IsPresent = true } },
            NumberWidth = 44,
            NumberGap = 14
        };

        using(var host = new ViewHost(lines, 320, 300))
        {
            var row = Assert.Single(host.FindAll<HangingText>(IsAnyRow));
            var text = TextOf(row.Inlines);

            Assert.Contains('\n', text);

            foreach(var line in row.TextLayout.TextLines)
            {
                Assert.True(line.Width <= row.Bounds.Width);
            }

            Assert.Equal(token, WithoutIndents(text));
            Assert.Equal(token, row.Line);
        }
    }

    private static bool IsAnyRow(HangingText row)
    {
        return true;
    }

    // a run is its text and every other piece of the line is a row break
    private static string TextOf(InlineCollection inlines)
    {
        var text = new StringBuilder();

        if(inlines == null)
            return string.Empty;

        foreach(var inline in inlines)
        {
            if(inline is Run run)
            {
                text.Append(run.Text);
            }
            else
            {
                text.Append('\n');
            }
        }

        return text.ToString();
    }

    private static string WithoutIndents(string text)
    {
        var joined = new StringBuilder();

        foreach(var part in TextPieces.PiecesOf(text, '\n'))
        {
            joined.Append(part.AsSpan().TrimStart());
        }

        return joined.ToString();
    }
}