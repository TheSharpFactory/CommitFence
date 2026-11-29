using System.Collections.Generic;

namespace CF.App.Review;

/// <summary>
/// The Files panel of a review: its rows, its head, and the disclosure that holds the clean files when there are too many to
/// name.
/// </summary>
internal sealed class ReviewPanelViewModel
{
    public ReviewPanelViewModel(IReadOnlyList<PanelFileViewModel> files, string head, CleanFilesViewModel clean)
    {
        Files = files;
        Head = head;
        Clean = clean;
    }

    /// <summary>The rows the panel lists.</summary>
    public IReadOnlyList<PanelFileViewModel> Files { get; }

    /// <summary>The line above the rows: how many files, and how many of them have findings.</summary>
    public string Head { get; }

    /// <summary>The disclosure of the clean files; null when they are few enough to be rows.</summary>
    public CleanFilesViewModel Clean { get; }

    /// <summary>Whether the review has files to list in its panel.</summary>
    public bool HasAny
    {
        get { return Files.Count > 0 || Clean != null; }
    }

    /// <summary>The panel of a page with no review.</summary>
    public static ReviewPanelViewModel None()
    {
        return new ReviewPanelViewModel(new List<PanelFileViewModel>(), string.Empty, null);
    }
}