using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;

namespace CF.Core.Services;

/// <summary>Runs a language's fixer on the reviewed tree and applies a preview to a matching working file.</summary>
public sealed class FixService : IFixService
{
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly ISnapshotStore _snapshots;
    private readonly IReviewLock _reviewLock;
    private readonly IFileSystem _files;

    /// <summary>Creates the service that previews and applies fixes.</summary>
    /// <param name="languages">The languages that provide available fixers.</param>
    /// <param name="snapshots">The private copies of reviewed trees.</param>
    /// <param name="reviewLock">The lock that protects reviews and fix previews.</param>
    /// <param name="files">The file system used to read and update source.</param>
    public FixService(IReadOnlyList<ILanguage> languages, ISnapshotStore snapshots, IReviewLock reviewLock, IFileSystem files)
    {
        _languages = languages;
        _snapshots = snapshots;
        _reviewLock = reviewLock;
        _files = files;
    }

    private static string ChangedFile { get; } = "The file changed after the review. Review again to fix this one.";

    /// <inheritdoc />
    public FixAnswer SuggestFix(FixRequest request)
    {
        var finding = request.Finding;

        if(finding.Source != FindingSource.EditorConfig || finding.File == null)
            return new FixAnswer();

        var language = RuleLanguages.Find(_languages, finding.Language);
        var fixer = language == null ? null : language.Fixer;

        if(fixer == null)
            return new FixAnswer();

        try
        {
            using(var held = _reviewLock.Acquire(request.Repository))
            {
                return Preview(request, fixer, finding.File);
            }
        }
        catch(Exception exception)
        {
            return new FixAnswer(Reason: ReviewBoundary.MessageOf(exception));
        }
    }

    /// <inheritdoc />
    public FixApplied ApplyFix(Fix fix)
    {
        try
        {
            using(var held = _reviewLock.Acquire(fix.Repository))
            {
                var folder = fix.Repository.WorkFolder;

                if(!TryFileIn(folder, fix.File, out var path) || !Matches(path, fix.Before))
                    return new FixApplied(ChangedFile) { FileChanged = true };

                return Replace(fix, path);
            }
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is TimeoutException)
        {
            return new FixApplied(exception.Message);
        }
    }

    private FixAnswer Preview(FixRequest request, IFixer fixer, string file)
    {
        var repository = request.Repository;
        var folder = _snapshots.MoveTo(repository, request.Tree);

        try
        {
            if(!TryFileIn(folder, file, out var path) || !_files.FileExists(path))
                return new FixAnswer();

            var project = request.Finding.ProjectFile;

            if(project != null && !TryFileIn(folder, project, out _))
                return new FixAnswer(Reason: "The build project is outside the reviewed tree.");

            var before = ReadBytes(path);
            var originalUntracked = new HashSet<string>(_snapshots.ReadUntrackedFiles(repository), StringComparer.Ordinal);
            var freshFiles = new List<string>();
            FixAttempt attempt;

            try
            {
                attempt = fixer.Change(folder, request.Finding);
            }
            finally
            {
                foreach(var untracked in _snapshots.ReadUntrackedFiles(repository))
                {
                    if(!originalUntracked.Contains(untracked))
                        freshFiles.Add(untracked);
                }

                foreach(var freshFile in freshFiles)
                {
                    if(TryFileIn(folder, freshFile, out var freshPath))
                        _files.DeleteFile(freshPath);
                }
            }

            if(!attempt.Ran || attempt.Reason != null)
                return new FixAnswer(Reason: attempt.Reason);

            if(freshFiles.Count > 0)
                return new FixAnswer(Reason: "The formatter created another file.");

            if(ChangedAnotherFile(_snapshots.ReadChangedFiles(repository), file))
                return new FixAnswer(Reason: "The formatter changed another file.");

            if(!TryFileIn(folder, file, out path) || !_files.FileExists(path))
                return new FixAnswer(Reason: "The formatter did not leave a regular file to apply.");

            var after = FixSource.KeepEndings(before, ReadBytes(path));

            if(before.AsSpan().SequenceEqual(after))
                return new FixAnswer();

            var original = FixSource.Read(before);
            var formatted = FixSource.Read(after);
            var patch = FixSource.SameLines(original, formatted) ? string.Empty
                : _snapshots.MakePatch(repository, file, original.Text, formatted.Text);

            return new FixAnswer(new Fix(before, after)
            {
                Repository = repository,
                File = file,
                RuleId = request.Finding.RuleId,
                Patch = patch,
                ByteChanges = FixSource.DescribeChanges(original, formatted, patch.Length == 0)
            });
        }
        finally
        {
            _snapshots.MoveTo(repository, request.Tree);
        }
    }

    private static bool ChangedAnotherFile(IReadOnlyList<string> paths, string file)
    {
        foreach(var changed in paths)
        {
            if(string.CompareOrdinal(changed, file) != 0)
                return true;
        }

        return false;
    }

    private FixApplied Replace(Fix fix, string path)
    {
        var temporaryPath = path + $".{Guid.NewGuid():N}.new";

        _files.WriteNewFile(temporaryPath, fix.After.Span);
        try
        {
            if(!TryFileIn(fix.Repository.WorkFolder, fix.File, out _) || !Matches(path, fix.Before))
                return new FixApplied(ChangedFile) { FileChanged = true };

            _files.ReplaceFile(temporaryPath, path);
            return new FixApplied();
        }
        finally
        {
            _files.DeleteFile(temporaryPath);
        }
    }

    private bool Matches(string path, ReadOnlyMemory<byte> expected)
    {
        return _files.FileExists(path) && ReadBytes(path).AsSpan().SequenceEqual(expected.Span);
    }

    private byte[] ReadBytes(string path)
    {
        using(var input = _files.OpenRead(path))
        {
            using(var bytes = new MemoryStream())
            {
                input.CopyTo(bytes);
                return bytes.ToArray();
            }
        }
    }

    private bool TryFileIn(string folder, string file, out string path)
    {
        var root = _files.ResolveRealPath(folder);

        path = Path.GetFullPath(file, root);
        var relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');

        return !Path.IsPathRooted(file) && file.Length > 0
            && string.Equals(relative, file, StringComparison.Ordinal)
            && HasPlainSegments(relative.AsSpan())
            && string.Equals(_files.ResolveRealPath(path), path, StringComparison.Ordinal);
    }

    private static bool HasPlainSegments(ReadOnlySpan<char> remaining)
    {
        while(!remaining.IsEmpty)
        {
            var separator = remaining.IndexOf('/');
            var part = separator < 0 ? remaining : remaining.Slice(0, separator);

            if(part.SequenceEqual(".") || part.SequenceEqual("..") || part.Contains(':'))
                return false;

            remaining = separator < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(separator + 1);
        }

        return true;
    }
}