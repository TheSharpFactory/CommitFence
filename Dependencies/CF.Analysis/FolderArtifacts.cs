using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using CF.Analysis.Style;
using CF.Core.Code;

namespace CF.Analysis;

/// <summary>
/// The walked files of one folder with their rule findings and their style findings, read at the same time: each file has
/// its own place in the result, so the order of the result does not depend on the order of the work.
/// </summary>
internal sealed class FolderArtifacts
{
    private readonly ProjectAnalysis _analysis;
    private readonly IReadOnlyList<string> _paths;
    private readonly Dictionary<string, string> _projectFolders;
    private readonly FolderChecks _checks;
    private readonly WalkedFile[] _files;
    private readonly StyleFileReview[] _styles;
    private readonly Exception[] _failures;

    /// <summary>
    /// Starts the walk of a folder's files.
    /// </summary>
    /// <param name="analysis">What the compiler says of the files.</param>
    /// <param name="paths">The full paths of the files.</param>
    /// <param name="projectFolders">The project folder of each file that has one, keyed by the file's path; read, never changed.</param>
    /// <param name="checks">What the files are judged by; only asked, never told anything here.</param>
    public FolderArtifacts(ProjectAnalysis analysis, IReadOnlyList<string> paths, Dictionary<string, string> projectFolders, FolderChecks checks)
    {
        _analysis = analysis;
        _paths = paths;
        _projectFolders = projectFolders;
        _checks = checks;
        _files = new WalkedFile[paths.Count];
        _styles = new StyleFileReview[paths.Count];
        _failures = new Exception[paths.Count];
    }

    /// <summary>The walked files, in the order of the paths: each is judged by the rules, unless it waits for the other files.</summary>
    public IReadOnlyList<WalkedFile> Files
    {
        get { return _files; }
    }

    /// <summary>The style review of each file with its findings, in the order of the paths; null for a file with no check on.</summary>
    public IReadOnlyList<StyleFileReview> Styles
    {
        get { return _styles; }
    }

    /// <summary>Walks one file; may run for different files at the same time. A failure is kept for <see cref="ThrowFirstFailure" />.</summary>
    /// <param name="index">The place of the file in the paths.</param>
    public void Walk(int index)
    {
        try
        {
            WalkFile(index);
        }
        catch(Exception exception)
        {
            _failures[index] = exception;
        }
    }

    /// <summary>Throws the failure of the first file, in the order of the paths, that failed; does nothing when none did.</summary>
    /// <exception cref="CodeReadException">A file has a syntax error.</exception>
    public void ThrowFirstFailure()
    {
        foreach(var failure in _failures)
        {
            if(failure != null)
                ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    // the rule findings and the style findings come from the one model of the file, which is not kept
    private void WalkFile(int index)
    {
        var path = _paths[index];
        var model = _analysis.ModelOf(path);

        FileWalking.RejectSyntaxErrors(model.SyntaxTree, path);

        _projectFolders.TryGetValue(path, out var projectFolder);

        var walked = FileWalking.Walk(model, new FileWalk { Path = path, NamedPath = path.Replace('\\', '/'), ProjectFolder = projectFolder, JoinsConstFields = true });

        // judged now, so that the artifacts of the file are not kept until the last file is walked
        if(!_checks.RuleJudge.WaitsForAllFiles(walked))
            walked = walked.Judged(_checks.RuleJudge.Judge(walked));

        _files[index] = walked;

        var review = _checks.StyleReviewOf(path);

        if(review == null)
            return;

        review.Findings = review.Reporter.ForFile(model, review);
        _styles[index] = review;
    }
}