namespace CF.Adapters.Updates;

/// <summary>
/// One file or folder of the package: where it is, what it replaces, and how far the swap got.
/// </summary>
internal sealed class SwapStep
{
    public SwapStep(string newPath, string targetPath)
    {
        NewPath = newPath;
        TargetPath = targetPath;
        OldPath = targetPath + UpdateInstaller.OldSuffix;
    }

    public string NewPath { get; }

    public string TargetPath { get; }

    public string OldPath { get; }

    public bool MovedTarget { get; set; }

    public bool MovedNew { get; set; }
}