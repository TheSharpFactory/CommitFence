using CF.Analysis;
using CF.Core.Code;
using CF.Languages.CSharp.Reader;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// What a review still asks of C#'s own tools: which files say how a project is built.
/// </summary>
/// <remarks>
/// It builds nothing and never changes the reviewed tree.
/// </remarks>
internal sealed class CSharpToolchain : IToolchain
{
    public bool IsProjectFile(string path)
    {
        return ProjectFileReader.IsProjectFile(path);
    }

    /// <summary>Directory.Build.props and Directory.Build.targets, which the build of every project below them reads.</summary>
    public bool IsSharedBuildFile(string path)
    {
        return CodeAnalyzer.IsSharedBuildFile(path);
    }
}