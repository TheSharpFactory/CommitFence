using System.Linq;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace CF.App.Rules.Page;

/// <summary>
/// Keeps the highlighted entry of a picker in view while the keys move it, so that a list that scrolls inside the picker can be walked
/// from the keyboard alone.
/// </summary>
internal sealed class PickerHighlight
{
    private readonly Control _panel;

    public PickerHighlight(Control panel)
    {
        _panel = panel;
    }

    /// <summary>
    /// Posts the look for the highlighted entry to the interface's thread, to run after the layout.
    /// </summary>
    public void Reveal()
    {
        Dispatcher.UIThread.Post(BringHighlightedIntoView, DispatcherPriority.Loaded);
    }

    private void BringHighlightedIntoView()
    {
        foreach(var entry in _panel.GetVisualDescendants().OfType<Button>())
        {
            if(entry.Classes.Contains("highlight"))
            {
                entry.BringIntoView();
                return;
            }
        }
    }
}