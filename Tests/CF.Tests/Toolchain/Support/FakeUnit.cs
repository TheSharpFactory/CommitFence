using System.Collections.Generic;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// One target framework of a project of the fake tree: the files it compiles and the projects it references.
/// </summary>
internal sealed class FakeUnit
{
    public FakeUnit(string framework, IReadOnlyList<string> compiles, IReadOnlyList<string> references, IReadOnlyList<string> defines = null, string intermediateAssembly = null)
    {
        Framework = framework;
        Compiles = compiles;
        References = references;
        Defines = defines ?? new List<string>();
        IntermediateAssembly = intermediateAssembly;
    }

    public string Framework { get; }

    /// <summary>
    /// Paths of the source files, relative to the tree.
    /// </summary>
    public IReadOnlyList<string> Compiles { get; }

    /// <summary>
    /// Paths of the referenced project files, relative to the tree.
    /// </summary>
    public IReadOnlyList<string> References { get; }

    public IReadOnlyList<string> Defines { get; }

    /// <summary>
    /// The path of the compiler's output in obj, relative to the tree or absolute; the default is inside the tree.
    /// </summary>
    public string IntermediateAssembly { get; }
}