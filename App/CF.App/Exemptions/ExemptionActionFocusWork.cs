using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace CF.App.Exemptions;

/// <summary>
/// Focuses the first revealed row action button after "Show all" expands a row's actions.
/// </summary>
internal sealed class ExemptionActionFocusWork
{
    private readonly ItemsControl _actions;
    private readonly int _index;

    public ExemptionActionFocusWork(ItemsControl actions, int index)
    {
        _actions = actions;
        _index = index;
    }

    public void Run()
    {
        _actions.UpdateLayout();
        var container = _actions.ContainerFromIndex(_index);

        if(container == null)
            return;

        foreach(var visual in container.GetVisualDescendants())
        {
            if(visual is Button button)
            {
                button.Focus(NavigationMethod.Tab);
                return;
            }
        }
    }
}