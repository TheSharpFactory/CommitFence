using CF.Core.Code;
using CF.Languages.CSharp.Reader;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// What a review still asks of C#'s own tools: which files are project files.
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
}