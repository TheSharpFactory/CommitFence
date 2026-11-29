namespace CF.App.Rules.Page;

/// <summary>
/// A control named by what it belongs to and which of that thing's controls it is, so that it can be found again when the list
/// is rebuilt and the control itself is gone.
/// </summary>
internal sealed class ControlRole
{
    public ControlRole(object item, int role)
    {
        Item = item;
        Role = role;
    }

    /// <summary>
    /// What the control belongs to: the model of a condition, of a path or of the page.
    /// </summary>
    public object Item { get; }

    /// <summary>
    /// Which of the controls of that model it is, counting from the first in reading order.
    /// </summary>
    public int Role { get; }
}