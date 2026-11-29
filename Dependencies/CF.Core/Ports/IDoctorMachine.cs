namespace CF.Core.Ports;

/// <summary>Read-only inspection of programs for Doctor.</summary>
public interface IDoctorMachine
{
    /// <summary>The path of the command-line program in the current installation.</summary>
    string ProgramPath { get; }

    /// <summary>The first executable with this name on the current PATH, or nothing.</summary>
    /// <param name="name">The executable file name to search for on PATH.</param>
    /// <returns>The full path to the matching executable, or <c>null</c> if none is found.</returns>
    string FindOnPath(string name);

    /// <summary>Whether the paths name the same file after resolving links.</summary>
    /// <param name="left">The first file path to compare.</param>
    /// <param name="right">The second file path to compare.</param>
    /// <returns><c>true</c> if both paths resolve to the same underlying file; otherwise, <c>false</c>.</returns>
    bool SamePath(string left, string right);

    /// <summary>Reads a version from a file without starting or loading it.</summary>
    /// <param name="path">The path to the executable or assembly file.</param>
    /// <returns>The product or file version string, or <c>null</c> when none can be read.</returns>
    string ReadVersion(string path);

    /// <summary>Whether Git can run this file as a hook.</summary>
    /// <param name="path">The hook file path to check.</param>
    /// <returns><c>true</c> if the file exists and has execute permission where required; otherwise, <c>false</c>.</returns>
    bool IsExecutable(string path);
}