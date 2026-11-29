using System.Collections.Generic;
using CF.App.Review;
using Xunit;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The one file of the Files panel that a test asks for: by its path, by being not reviewed, or by the reason it was not.
/// </summary>
internal static class PanelFiles
{
    public static PanelFileViewModel SingleWithPath(IReadOnlyList<PanelFileViewModel> files, string path)
    {
        var matches = new List<PanelFileViewModel>();

        foreach(var file in files)
        {
            if(string.CompareOrdinal(file.Path, path) == 0)
                matches.Add(file);
        }

        return Assert.Single(matches);
    }

    public static PanelFileViewModel SingleNotReviewed(IReadOnlyList<PanelFileViewModel> files)
    {
        var matches = new List<PanelFileViewModel>();

        foreach(var file in files)
        {
            if(file.IsNotReviewed)
                matches.Add(file);
        }

        return Assert.Single(matches);
    }

    public static PanelFileViewModel SingleWithReason(IReadOnlyList<PanelFileViewModel> files, string reason)
    {
        var matches = new List<PanelFileViewModel>();

        foreach(var file in files)
        {
            if(string.CompareOrdinal(file.NotReviewedReason, reason) == 0)
                matches.Add(file);
        }

        return Assert.Single(matches);
    }
}