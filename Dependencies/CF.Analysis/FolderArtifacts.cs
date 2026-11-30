using System;
using System.Collections.Generic;
using System.IO;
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
    private readonly string _root;
    private readonly IReadOnlyList<string> _paths;
    private readonly WalkedFile[] _files;
    private readonly Exception[] _failures;

    public FolderArtifacts(ProjectAnalysis analysis, string root, IReadOnlyList<string> paths)
    {
        _analysis = analysis;
        _root = root;
        _paths = paths;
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

        return FileWalking.Walk(model, new FileWalk { Path = path, NamedPath = RelativeTo(path), JoinsConstFields = true });
    }

    // Forward slashes, as the path of a file is written in a repository.
    private string RelativeTo(string path)
    {
        return Path.GetRelativePath(_root, path).Replace('\\', '/');
    }
}