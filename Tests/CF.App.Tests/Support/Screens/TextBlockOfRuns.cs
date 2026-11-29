using Avalonia.Controls;
using Avalonia.Controls.Documents;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// A text whose runs, put one after the other, say exactly the given text.
/// </summary>
internal sealed class TextBlockOfRuns
{
    private readonly string _text;

    public TextBlockOfRuns(string text)
    {
        _text = text;
    }

    public bool Matches(TextBlock block)
    {
        if(block.Inlines == null)
            return false;

        var runs = string.Empty;

        foreach(var inline in block.Inlines)
        {
            if(inline is Run run)
                runs += run.Text;
        }

        return string.CompareOrdinal(runs, _text) == 0;
    }
}