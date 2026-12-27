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
        var files = UnifiedDiffParser.Parse(diff, FindLanguage);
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
        var files = new List<ChangedFile>();

        foreach(var path in request.Paths)
        {
            files.Add(WholeFileOf(path));
        }

        var noun = files.Count == 1 ? "file" : "files";
        var note = $"{label}: {files.Count} {noun}.";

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