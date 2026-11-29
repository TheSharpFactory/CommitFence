using System.Collections.Generic;
using CF.App.Architecture;

namespace CF.App.Tests.Support.Architecture;

/// <summary>
/// Orders the names of modules by where their boxes stand on the diagram, from left to right.
/// </summary>
internal sealed class BoxesLeftToRight
{
    private readonly IReadOnlyDictionary<string, ModuleBox> _boxes;

    public BoxesLeftToRight(IReadOnlyDictionary<string, ModuleBox> boxes)
    {
        _boxes = boxes;
    }

    public int Compare(string left, string right)
    {
        return _boxes[left].X.CompareTo(_boxes[right].X);
    }
}