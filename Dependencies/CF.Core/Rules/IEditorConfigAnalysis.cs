namespace CF.Core.Rules;

/// <summary>
/// What the analysis of a language can also do when it checks the style a repository's .editorconfig files ask for.
/// </summary>
public interface IEditorConfigAnalysis
{
    /// <summary>
    /// Whether the text of an .editorconfig file says that no file above it applies.
    /// </summary>
    /// <param name="text">The text of the file.</param>
    /// <returns>True for a file that says it is the root.</returns>
    bool IsEditorConfigRoot(string text);

    /// <summary>
    /// Starts the style checks of one review of one repository. What it keeps of the .editorconfig files lives only as long
    /// as the object, so a review of another version of the files takes a new one.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder, which the named .editorconfig lines are told relative to.</param>
    /// <returns>The review.</returns>
    IEditorConfigReview CreateEditorConfigReview(string repositoryFolder);
}