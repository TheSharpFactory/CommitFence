using System.Xml.Linq;

namespace CF.Analysis.Build;

/// <summary>
/// One file of a project's build, read as XML.
/// </summary>
internal sealed class BuildFile
{
    public BuildFile(string path, BuildFileRole role, XElement root)
    {
        Path = path;
        Role = role;
        Root = root;
    }

    /// <summary>The full path of the file.</summary>
    public string Path { get; }

    /// <summary>What the file is to the build.</summary>
    public BuildFileRole Role { get; }

    /// <summary>The root element of the file.</summary>
    public XElement Root { get; }
}