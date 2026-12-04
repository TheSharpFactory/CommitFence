namespace CF.Core.Rules;

/// <summary>
/// One thing the reading of a project could not tell, and what the analysis did instead: a note of the review, never a
/// failure of it.
/// </summary>
public sealed class ProjectNote
{
    /// <summary>
    /// Creates a note.
    /// </summary>
    /// <param name="file">The full path of the file the note is about.</param>
    /// <param name="sentence">What could not be told and what was done instead, in plain words, without the file's name.</param>
    public ProjectNote(string file, string sentence)
    {
        File = file;
        Sentence = sentence;
    }

    /// <summary>
    /// The full path of the file the note is about.
    /// </summary>
    public string File { get; }

    /// <summary>
    /// What could not be told and what was done instead, in plain words, without the file's name.
    /// </summary>
    public string Sentence { get; }
}