using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The compiler-warning artifacts of a file: the warnings the compiler gave on it. None yet.
/// </summary>
internal sealed partial class MeaningApplier
{
    private static List<Artifact> CreateCompilerWarnings(CodeFile file)
    {
        return new List<Artifact>();
    }
}
