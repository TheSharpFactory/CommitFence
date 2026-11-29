using System.Windows.Input;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>
/// What the verdict of a folder review is written from: the result, the files the list shows, the rule chosen and the name of the
/// folder.
/// </summary>
internal sealed class FolderVerdictRequest
{
    /// <summary>The result of the folder review.</summary>
    public ReviewResult Result { get; init; }

    /// <summary>The files the list shows, with findings of the rule chosen when one is.</summary>
    public int FilesShown { get; init; }

    /// <summary>The rule chosen in the count by rule; null when all findings are shown.</summary>
    public string ChosenRule { get; init; }

    /// <summary>The folder or project file the review is of, as the picker names it.</summary>
    public string Label { get; init; }

    /// <summary>What the filter piece of a chosen rule does when it is cleared.</summary>
    public ICommand ClearRule { get; init; }
}