namespace CF.App.Tests.Support.Review;

/// <summary>
/// A row of a list as a control of the window: how far from the top it is, and the data it stands for.
/// </summary>
internal sealed class RowOnScreen
{
    public RowOnScreen(double top, object data)
    {
        Top = top;
        Data = data;
    }

    public double Top { get; }

    public object Data { get; }
}