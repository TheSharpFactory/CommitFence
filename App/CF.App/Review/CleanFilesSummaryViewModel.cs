namespace CF.App.Review;

internal sealed class CleanFilesSummaryViewModel(string text) : ReviewListItemViewModel
{
    public string Text { get; } = text;
}
