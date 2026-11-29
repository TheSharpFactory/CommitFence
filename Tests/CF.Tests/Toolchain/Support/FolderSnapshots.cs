using System;
using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// The private copy of the review: every tree name leads to a folder the test made, and a tree the test did not name leads
/// to the folder of the tree under review.
/// </summary>
internal sealed class FolderSnapshots : ISnapshotStore
{
    private readonly string _fallback;
    private readonly Dictionary<string, string> _folders = new Dictionary<string, string>(StringComparer.Ordinal);

    public FolderSnapshots(string fallback)
    {
        _fallback = fallback;
    }

    public List<string> Moves { get; } = new List<string>();

    public void Add(string tree, string folder)
    {
        _folders[tree] = folder;
    }

    public IReadOnlyList<string> ReadChangedFiles(RepositoryLocation repository)
    {
        throw new NotSupportedException();
    }

    public string MakePatch(RepositoryLocation repository, string file, string before, string after)
    {
        throw new NotSupportedException();
    }

    public IReadOnlyList<string> ReadUntrackedFiles(RepositoryLocation repository)
    {
        throw new NotSupportedException();
    }

    public string MoveTo(RepositoryLocation repository, string tree)
    {
        Moves.Add(tree);
        return _folders.TryGetValue(tree, out var folder) ? folder : _fallback;
    }
}