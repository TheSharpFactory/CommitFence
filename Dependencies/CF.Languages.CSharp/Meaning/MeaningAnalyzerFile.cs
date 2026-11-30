using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The analyzer of ours that ships beside the programs.
/// </summary>
/// <remarks>
/// It ships in CommitFence's own folder and is never copied into a reviewed repository.
/// </remarks>
internal static class MeaningAnalyzerFile
{
    public static string PathBeside(string programFolder)
    {
        return ToolchainPaths.Combine(programFolder, "analyzers/CF.Meaning.dll");
    }
}