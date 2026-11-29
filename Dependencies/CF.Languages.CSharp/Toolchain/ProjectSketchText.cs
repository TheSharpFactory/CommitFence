using System.Xml.Linq;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// A cached XML project or import file read during project sketching, together with whether it could not be parsed cleanly.
/// </summary>
internal sealed class ProjectSketchText
{
    public ProjectSketchText(XDocument document, bool uncertain)
    {
        Document = document;
        Uncertain = uncertain;
    }

    public XDocument Document { get; }

    public bool Uncertain { get; }
}