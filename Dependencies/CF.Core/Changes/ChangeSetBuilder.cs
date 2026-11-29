using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// Turns the difference between two trees, or the files of one tree, into a change set: gives each file its language
/// and notes the rule files.
/// </summary>
internal sealed class ChangeSetBuilder
{
    private static readonly string[] _ruleFileNames = new string[] { ".editorconfig", "commitfence.json" };

    private readonly IGit _git;
    private readonly RepositoryLocation _repository;
    private readonly IReadOnlyList<ILanguage> _languages;

    public ChangeSetBuilder(IGit git, RepositoryLocation repository, IReadOnlyList<ILanguage> languages)
    {
        _git = git;
        _repository = repository;
        _languages = languages;
    }

    public ChangeSet Build(string label, string before, string afterTree)
    {
        var diff = _git.ReadDiff(_repository, before, afterTree);
        var files = ReadAsTextWhatGitGaveNoLinesFor(UnifiedDiffParser.Parse(diff, FindLanguage), before, afterTree);
        var noun = files.Count == 1 ? "file" : "files";
        var beforeTree = _git.ResolveTree(_repository, before);

        if(beforeTree == null)
            beforeTree = _git.EmptyTree(_repository);

        return ChangeSet.ForChanges(new ChangeSetRequest
        {
            Label = label,
            BeforeTree = beforeTree,
            Tree = afterTree,
            Files = files,
            Note = $"{label}: {files.Count} changed {noun}."
        }, FindRuleFiles(files));
    }

    /// <summary>
    /// The files of the tree that are given, each an added file with every line touched. There is no diff to read: a
    /// whole review has no tree before.
    /// </summary>
    public ChangeSet BuildWhole(WholeChangeSetRequest request)
    {
        var label = request.Label;
        var commit = request.Commit;
        var files = new List<ChangedFile>();

        foreach(var path in request.Paths)
        {
            files.Add(WholeFileOf(path));
        }

        var noun = files.Count == 1 ? "file" : "files";
        var shortCommit = commit.AsSpan(0, Math.Min(10, commit.Length)).ToString();
        var note = $"{label} at commit {shortCommit}: {files.Count} {noun}.";

        return ChangeSet.ForWholeReview(new ChangeSetRequest
        {
            Label = label,
            BeforeTree = _git.EmptyTree(_repository),
            Tree = request.Tree,
            Files = files,
            Note = note
        }, request.Folder);
    }

    private ChangedFile WholeFileOf(string path)
    {
        return new ChangedFile
        {
            Path = path,
            Language = FindLanguage(path),
            Status = ChangeStatus.Added,
            ChangedLines = new List<LineRange> { LineRange.ForWholeFile() }
        };
    }

    /// <summary>
    /// A file a language owns that git wrote without lines (the repository says not to compare it, or git takes it for
    /// binary) is read once more as text, so that it behaves as any other file: what the change touched is judged, an
    /// old breach is let go. Files no language owns are never read as text. A file the second reading does not give stays
    /// touched on every line: more is reviewed, never less.
    /// </summary>
    private IReadOnlyList<ChangedFile> ReadAsTextWhatGitGaveNoLinesFor(IReadOnlyList<ChangedFile> files, string before, string after)
    {
        var withoutLines = FindFilesWithoutLines(files);

        if(withoutLines.Count == 0)
            return files;

        // a renamed file is asked for with the name it left too, so that git still sees a rename and not a new file
        var namesOfEachFile = NamesOfEachFile(withoutLines);
        var diff = _git.ReadDiffAsText(_repository, before, after, namesOfEachFile);
        var read = UnifiedDiffParser.Parse(diff, FindLanguage);
        var result = new List<ChangedFile>();

        foreach(var file in files)
        {
            if(withoutLines.Contains(file))
            {
                result.Add(WithLinesOf(file, read));
            }
            else
            {
                result.Add(file);
            }
        }

        return result;
    }

    private static List<ChangedFile> FindFilesWithoutLines(IReadOnlyList<ChangedFile> files)
    {
        var withoutLines = new List<ChangedFile>();

        foreach(var file in files)
        {
            if(file.Language != null && file.Status != ChangeStatus.Deleted && TouchesWholeFile(file))
                withoutLines.Add(file);
        }

        return withoutLines;
    }

    private static bool TouchesWholeFile(ChangedFile file)
    {
        foreach(var range in file.ChangedLines)
        {
            if(range.IsWholeFile)
                return true;
        }

        return false;
    }

    private static List<IReadOnlyList<string>> NamesOfEachFile(List<ChangedFile> files)
    {
        var namesOfEachFile = new List<IReadOnlyList<string>>();

        foreach(var file in files)
        {
            var names = new List<string>();

            if(file.Path != null)
                names.Add(file.Path);

            if(file.PreviousPath != null)
                names.Add(file.PreviousPath);

            namesOfEachFile.Add(names);
        }

        return namesOfEachFile;
    }

    private static ChangedFile WithLinesOf(ChangedFile file, IReadOnlyList<ChangedFile> read)
    {
        var found = FindByPath(read, file.Path);

        if(found == null || found.ChangedLines.Count == 0 || TouchesWholeFile(found))
            return file;

        return new ChangedFile
        {
            Path = file.Path,
            Language = file.Language,
            Status = file.Status,
            ChangedLines = found.ChangedLines,
            PreviousPath = file.PreviousPath
        };
    }

    private static ChangedFile FindByPath(IReadOnlyList<ChangedFile> files, string path)
    {
        foreach(var file in files)
        {
            if(string.Equals(file.Path, path, StringComparison.Ordinal))
                return file;
        }

        return null;
    }

    private static List<string> FindRuleFiles(IReadOnlyList<ChangedFile> files)
    {
        var ruleFiles = new List<string>();

        foreach(var file in files)
        {
            if(IsRuleFile(file.Path))
                ruleFiles.Add(file.Path);
        }

        return ruleFiles;
    }

    private string FindLanguage(string path)
    {
        foreach(var language in _languages)
        {
            if(language.OwnsFile(path))
                return language.Id;
        }

        return null;
    }

    private static bool IsRuleFile(string path)
    {
        var name = path.AsSpan(path.LastIndexOf('/') + 1);

        // the file system of a developer's machine may spell the name in other letters, so case is ignored here
        foreach(var ruleFileName in _ruleFileNames)
        {
            if(name.Equals(ruleFileName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}