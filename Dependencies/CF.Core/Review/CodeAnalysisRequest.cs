using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// What judging one file with the analysis of its language needs: the file, its text and the rules that apply to it.
/// </summary>
internal sealed class CodeAnalysisRequest
{
    // what git says of its failure is left out: it can name paths on this machine
    private static string GitFailed { get; } = "style checks not made: git could not read an .editorconfig file of the version under review; review again";

    public FileToReview File { get; init; }

    public CodeFile Code { get; init; }

    public ICodeAnalysis Analysis { get; init; }

    public IReadOnlyList<RuleDefinition> Rules { get; init; }

    /// <summary>The file's project as the analysis read it; null when the review has no repository's folder.</summary>
    public ProjectContext Project { get; init; }

    /// <summary>
    /// Whether the file was named for the review, which read its text from disk; passed on in <see cref="StyleFile" />, with
    /// that text.
    /// </summary>
    public bool IsNamedFile { get; init; }

    /// <summary>
    /// The style checks, ready for the file; null when the language has none, the review has no repository's folder, or
    /// they could not be prepared.
    /// </summary>
    public IEditorConfigReview Style { get; private set; }

    /// <summary>The file as <see cref="Style" /> takes it, its read path spelled as its .editorconfig files' are.</summary>
    public FileToReview StyleFile { get; private set; }

    /// <summary>Why the style checks could not be prepared, which leaves the file not reviewed in full; otherwise nothing.</summary>
    public string StyleFailure { get; private set; }

    /// <summary>
    /// Prepares the style checks for the file from the .editorconfig files of the version under review.
    /// </summary>
    /// <param name="projects">The projects of the review for the file's language and store.</param>
    /// <param name="repositoryFolder">The full path of the repository's folder; null when the review has none.</param>
    public void PrepareStyle(ProjectContexts projects, string repositoryFolder)
    {
        if(repositoryFolder == null)
            return;

        var sourcePath = ReviewStyles.SourcePath(repositoryFolder, File.ReadPath);

        try
        {
            Style = projects.PrepareStyle(repositoryFolder, sourcePath);
        }
        catch(AnalysisNotReadyException exception)
        {
            StyleFailure = "style checks not made: " + exception.Message;
        }
        catch(GitException)
        {
            StyleFailure = GitFailed;
        }
        catch(TimeoutException)
        {
            StyleFailure = GitFailed;
        }

        if(Style == null)
            return;

        // the text of a named file is the one the review read; only then is the code there for certain: a folder has none
        StyleFile = new FileToReview(File.ReportedPath, sourcePath)
        {
            Change = File.Change,
            TextFromGit = File.TextFromGit,
            TextFromWorkingFolder = IsNamedFile ? Code.Content : File.TextFromWorkingFolder,
            IsNamedFile = IsNamedFile
        };
    }
}