using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// The project files as one tree git holds them: the tree is listed once, when a folder is first asked about, and each file
/// is read from git, whatever the working folder holds.
/// </summary>
internal sealed class GitTreeFileStore : IProjectFileStore
{
    private readonly IGit _git;
    private readonly RepositoryLocation _repository;
    private readonly string _root;
    private Dictionary<string, List<string>> _folders;

    /// <summary>
    /// Starts the store of a tree.
    /// </summary>
    /// <param name="git">What reads git.</param>
    /// <param name="repository">The repository that holds the tree.</param>
    /// <param name="tree">The tree under review.</param>
    public GitTreeFileStore(IGit git, RepositoryLocation repository, string tree)
    {
        _git = git;
        _repository = repository;
        Key = tree;
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repository.WorkFolder));
    }

    public string Key { get; }

    /// <remarks>A failure of git is not caught: the change set is then not reviewed.</remarks>
    public IReadOnlyList<string> FilesIn(string folder)
    {
        if(_folders == null)
            _folders = ListTree();

        var key = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

        if(_folders.TryGetValue(key, out var files))
            return files;

        return Array.Empty<string>();
    }

    /// <remarks>A failure of git is not caught: the change set is then not reviewed.</remarks>
    public string ReadText(string path)
    {
        var relative = Path.GetRelativePath(_root, Path.GetFullPath(path)).Replace('\\', '/');

        return _git.ReadFile(_repository, Key, relative);
    }

    /// <remarks>The blob of the tree under review, with the failures of git as <see cref="ReadText"/> has them.</remarks>
    public string ReadConfig(string repositoryFolder, string absolutePath)
    {
        return ReadText(absolutePath);
    }

    private Dictionary<string, List<string>> ListTree()
    {
        var folders = new Dictionary<string, List<string>>(ProjectFolders.PathComparer());

        foreach(var relative in _git.ListFiles(_repository, Key, string.Empty))
        {
            var full = Path.GetFullPath(Path.Combine(_root, relative));
            var folder = Path.GetDirectoryName(full);

            if(!folders.TryGetValue(folder, out var files))
            {
                files = new List<string>();
                folders.Add(folder, files);
            }

            files.Add(full);
        }

        return folders;
    }
}