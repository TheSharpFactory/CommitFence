using Avalonia.Threading;

namespace CF.App.Rules.Page;

/// <summary>
/// Opens the property picker of a condition once the page has laid out the condition that was just added.
/// </summary>
internal sealed class ConditionPickerOpening
{
    private readonly ConditionViewModel _condition;

    public ConditionPickerOpening(ConditionViewModel condition)
    {
        _condition = condition;
    }

    /// <summary>
    /// Posts the opening to the interface's thread, to run after the layout.
    /// </summary>
    public void Post()
    {
        Dispatcher.UIThread.Post(Run, DispatcherPriority.Loaded);
    }

    private void Run()
    {
        _condition.OpenPropertyPicker(false);
    }
}