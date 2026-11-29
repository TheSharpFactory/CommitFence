using CF.Core.Findings;
using CF.Core.Ports;

namespace CF.Core.Fixes;

/// <summary>The finding and the exact repository tree that was reviewed.</summary>
public sealed record FixRequest
{
    /// <summary>
    /// Creates the request.
    /// </summary>
    /// <param name="repository">The repository the finding was made in.</param>
    /// <param name="tree">The tree that was reviewed, as git names it.</param>
    /// <param name="finding">The finding to fix.</param>
    public FixRequest(RepositoryLocation repository, string tree, Finding finding)
    {
        Repository = repository;
        Tree = tree;
        Finding = finding;
    }

    /// <summary>The repository the finding was made in.</summary>
    public RepositoryLocation Repository { get; }

    /// <summary>The tree that was reviewed, as git names it.</summary>
    public string Tree { get; }

    /// <summary>The finding to fix.</summary>
    public Finding Finding { get; }
}