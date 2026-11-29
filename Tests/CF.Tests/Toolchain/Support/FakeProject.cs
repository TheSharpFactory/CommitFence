using System.Collections.Generic;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// A project of the fake tree, as the build would describe it.
/// </summary>
internal sealed class FakeProject
{
    public FakeProject(string path, params FakeUnit[] units)
    {
        Path = path;
        Units = units;
    }

    public string Path { get; }

    public IReadOnlyList<FakeUnit> Units { get; }

    public string Name
    {
        get { return System.IO.Path.GetFileNameWithoutExtension(Path); }
    }
}