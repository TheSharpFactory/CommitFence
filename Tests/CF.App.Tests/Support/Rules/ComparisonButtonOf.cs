using Avalonia.Controls;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The comparison button, shown, of one condition of a rule, found by the condition it is bound to.
/// </summary>
internal sealed class ComparisonButtonOf
{
    private readonly object _condition;

    public ComparisonButtonOf(object condition)
    {
        _condition = condition;
    }

    /// <summary>
    /// Tells whether the button is the comparison button of the condition.
    /// </summary>
    /// <param name="button">The button to look at.</param>
    /// <returns>True when the button is shown, has the comparison style class and is bound to the condition.</returns>
    public bool Matches(Button button)
    {
        return button.Classes.Contains("comparison") && button.IsEffectivelyVisible && ReferenceEquals(button.DataContext, _condition);
    }
}