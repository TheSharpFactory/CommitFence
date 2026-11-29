using System.Collections.Generic;
using CF.App.Review;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The paths the Review screen lists, in the order it lists them: in the groups of findings, in the Files panel and in the
/// clean files.
/// </summary>
internal static class ShownPaths
{
    public static List<string> OfGroups(IReadOnlyList<FileGroupViewModel> groups)
    {
        var paths = new List<string>();

        foreach(var group in groups)
        {
            paths.Add(group.Path);
        }

        return paths;
    }

    public static List<string> OfPanel(IReadOnlyList<PanelFileViewModel> files)
    {
        var paths = new List<string>();

        foreach(var file in files)
        {
            paths.Add(file.Path);
        }

        return paths;
    }
}