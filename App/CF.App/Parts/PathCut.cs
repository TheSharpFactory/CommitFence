using System;

namespace CF.App.Parts;

/// <summary>
/// Cuts a path to a width at folder boundaries, from the left, and keeps the file name whole: "src/Billing/Invoices/Ledger.cs"
/// becomes "…/Invoices/Ledger.cs", then "…/Ledger.cs". Only when the name alone cannot fit is it cut, at its end.
/// </summary>
internal static class PathCut
{
    private static string Elision { get; } = "…/";
    private static string Ellipsis { get; } = "…";

    /// <param name="path">The whole path, with "/" between its parts.</param>
    /// <param name="width">The width the line has.</param>
    /// <param name="measure">The width of a text, in bold when the second argument is true.</param>
    public static PathParts Fit(string path, double width, Func<string, bool, double> measure)
    {
        var pathSpan = path.AsSpan();
        var cut = pathSpan.LastIndexOf('/') + 1;
        var folders = pathSpan.Slice(0, cut).ToString();
        var name = pathSpan.Slice(cut).ToString();
        var nameWidth = measure(name, true);

        if(measure(folders, false) + nameWidth <= width)
            return new PathParts(folders, name);

        var foldersSpan = folders.AsSpan();
        var searchFrom = 0;

        while(searchFrom < foldersSpan.Length)
        {
            var offset = foldersSpan.Slice(searchFrom).IndexOf('/');

            if(offset < 0)
                break;

            var slash = searchFrom + offset;
            var kept = Elision + foldersSpan.Slice(slash + 1).ToString();

            if(measure(kept, false) + nameWidth <= width)
                return new PathParts(kept, name);

            searchFrom = slash + 1;
        }

        return new PathParts(string.Empty, CutEnd(name, width, measure));
    }

    private static string CutEnd(string name, double width, Func<string, bool, double> measure)
    {
        if(measure(name, true) <= width)
            return name;

        var nameSpan = name.AsSpan();
        var length = nameSpan.Length;

        while(length > 0 && measure(nameSpan.Slice(0, length).ToString() + Ellipsis, true) > width)
            length--;

        return nameSpan.Slice(0, length).ToString() + Ellipsis;
    }
}