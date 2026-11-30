using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using CF.Core.Code;

namespace CF.Analysis;

/// <summary>
/// The artifacts of the files of one folder, read at the same time: each file has its own place in the result, so the
/// order of the result does not depend on the order of the work.
/// </summary>
internal sealed class FolderArtifacts
{
    private readonly ProjectAnalysis _analysis;
    private readonly IReadOnlyList<string> _paths;
    private readonly Dictionary<string, string> _projectFolders;
    private readonly WalkedFile[] _files;
    private readonly Exception[] _failures;

    /// <summary>
    /// Starts the walk of a folder's files.
    /// </summary>
    /// <param name="analysis">What the compiler says of the files.</param>
    /// <param name="paths">The full paths of the files.</param>
    /// <param name="projectFolders">The project folder of each file that has one, keyed by the file's path; read, never changed.</param>
    public FolderArtifacts(ProjectAnalysis analysis, IReadOnlyList<string> paths, Dictionary<string, string> projectFolders)
    {
        _analysis = analysis;
        _paths = paths;
        _projectFolders = projectFolders;
        _files = new WalkedFile[paths.Count];
        _failures = new Exception[paths.Count];
    }

    /// <summary>The walked files, in the order of the paths.</summary>
    public IReadOnlyList<WalkedFile> Files
    {
        get { return _files; }
    }

    /// <summary>Walks one file; may run for different files at the same time. A failure is kept for <see cref="ThrowFirstFailure" />.</summary>
    /// <param name="index">The place of the file in the paths.</param>
    public void Walk(int index)
    {
        try
        {
            _files[index] = WalkFile(_paths[index]);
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

    private WalkedFile WalkFile(string path)
    {
        var model = _analysis.ModelOf(path);

        FileWalking.RejectSyntaxErrors(model.SyntaxTree, path);

        _projectFolders.TryGetValue(path, out var projectFolder);

        return FileWalking.Walk(model, new FileWalk { Path = path, NamedPath = path.Replace('\\', '/'), ProjectFolder = projectFolder, JoinsConstFields = true });
    }
}