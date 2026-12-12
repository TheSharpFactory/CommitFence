using CF.App.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The row of a file in the Files panel.
/// </summary>
internal sealed class PanelFileRow
{
    private readonly string _path;

    public PanelFileRow(string path)
    {
        _path = path;
    }

    public bool Matches(FileRow row)
    {
        var file = row.DataContext as PanelFileViewModel;

        return row.IsEffectivelyVisible && file != null && string.CompareOrdinal(file.Path, _path) == 0;
    }
}