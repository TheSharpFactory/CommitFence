namespace CF.Core.Rules;

/// <summary>
/// The text of one file that says how a project is built, as the caller read it: a project file, or a file the build of
/// every project below its folder reads.
/// </summary>
public sealed class ProjectFileText
{
    /// <summary>
    /// Creates the text of one file.
    /// </summary>
    /// <param name="path">The full path of the file: where it is in the working folder, also when the text is the one git holds.</param>
    /// <param name="text">The text of the file.</param>
    public ProjectFileText(string path, string text)
    {
        Path = path;
        Text = text;
    }

    /// <summary>
    /// The full path of the file; its name tells what the file is to the build.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// The text of the file.
    /// </summary>
    public string Text { get; }
}