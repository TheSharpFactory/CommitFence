using System;
using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Tests.Review.Support;

/// <summary>
/// A toolchain that knows the project files of the test language and records the tree folders it was told to forget.
/// </summary>
internal sealed class FakeToolchain : IToolchain
{
    /// <summary>
    /// The tree folders the toolchain was told to forget, in order.
    /// </summary>
    public List<string> Forgotten { get; } = new List<string>();

    public bool IsProjectFile(string path)
    {
        // File extensions may vary in case on Windows paths.
        return path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
    }

    public void Forget(string treeFolder)
    {
        Forgotten.Add(treeFolder);
    }

    public static MeaningAnswers CompleteAnswers()
    {
        return new MeaningAnswers
        {
            Language = "csharp",
            Declarations = new List<MeaningDeclaration>(),
            Uses = new List<MeaningUse>(),
            Parts = new List<string>(),
            Gaps = new List<string>(),
            FailedBuilds = new List<string>(),
            TreeAssemblies = new List<string>()
        };
    }
}