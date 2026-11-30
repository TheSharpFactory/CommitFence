using System;
using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// The part of git the review of a change set asks for when the test hands it the change set: the empty tree and the files
/// of a tree.
/// </summary>
internal sealed class EmptyTreeGit : IGit
{
    public static string EmptyTreeName { get; } = "4b825dc642cb";

    public Dictionary<string, string> Files { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public string EmptyTree(RepositoryLocation repository)
    {
        return EmptyTreeName;
    }

    public string ReadFile(RepositoryLocation repository, string tree, string path)
    {
        return Files.TryGetValue(tree + ":" + path, out var text) ? text : null;
    }

    public RepositoryLocation FindRepository(string folder)
    {
        throw new NotSupportedException();
    }

    public bool IsShallow(RepositoryLocation repository)
    {
        throw new NotSupportedException();
    }

    public string ResolveCommit(RepositoryLocation repository, string revision)
    {
        throw new NotSupportedException();
    }

    public string ResolveTree(RepositoryLocation repository, string revision)
    {
        throw new NotSupportedException();
    }

    public IReadOnlyList<string> RemoteTrackingTips(RepositoryLocation repository, string remoteName)
    {
        throw new NotSupportedException();
    }

    public string CommonAncestor(RepositoryLocation repository, IReadOnlyList<string> commits)
    {
        throw new NotSupportedException();
    }

    public bool HasCommitsOutside(RepositoryLocation repository, string tip, IReadOnlyList<string> excluded)
    {
        throw new NotSupportedException();
    }

    public bool HasUnpublishedLocalCommits(RepositoryLocation repository, string remoteName)
    {
        throw new NotSupportedException();
    }

    public string WriteStagedTree(RepositoryLocation repository)
    {
        throw new NotSupportedException();
    }

    public IReadOnlyList<string> PathsDifferingInWorkFolder(RepositoryLocation repository, string tree, IReadOnlyList<string> paths, TreeOrigin origin)
    {
        throw new NotSupportedException();
    }

    public string ReadDiff(RepositoryLocation repository, string before, string after)
    {
        throw new NotSupportedException();
    }

    public string ReadDiffAsText(RepositoryLocation repository, string before, string after, IReadOnlyList<IReadOnlyList<string>> namesOfEachFile)
    {
        throw new NotSupportedException();
    }

    public IReadOnlyList<string> ListFiles(RepositoryLocation repository, string tree, string folder)
    {
        throw new NotSupportedException();
    }

    public string CurrentBranch(RepositoryLocation repository)
    {
        throw new NotSupportedException();
    }

    public bool HasUncommittedWork(RepositoryLocation repository, string folder)
    {
        throw new NotSupportedException();
    }

    public string CheckedOutBranch(RepositoryLocation repository)
    {
        throw new NotSupportedException();
    }

    public IReadOnlyList<string> RemoteNames(RepositoryLocation repository)
    {
        throw new NotSupportedException();
    }

    public string RemoteUrl(RepositoryLocation repository, string remoteName)
    {
        throw new NotSupportedException();
    }

    public string ConfiguredPushRemote(RepositoryLocation repository, string branch)
    {
        return null;
    }

    public string PushDefault(RepositoryLocation repository)
    {
        return null;
    }

    public BranchUpstream Upstream(RepositoryLocation repository, string branch)
    {
        throw new NotSupportedException();
    }
}