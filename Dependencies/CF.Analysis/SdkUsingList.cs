using System.Xml.Linq;

namespace CF.Analysis;

/// <summary>
/// The usings the .NET SDK adds to a C# project, as its own file writes them: the group of Using items whose condition reads
/// ImplicitUsings, with the conditions not evaluated.
/// </summary>
internal sealed class SdkUsingList
{
    public SdkUsingList(string file, XElement group)
    {
        File = file;
        Group = group;
    }

    /// <summary>The full path of the file of the SDK the group is read from, or would be read from when it was not found.</summary>
    public string File { get; }

    /// <summary>The item group, with its condition and its Using items; null when the file or the group was not found.</summary>
    public XElement Group { get; }
}