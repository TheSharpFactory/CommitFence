namespace CF.Cli.Console;

/// <summary>The repository and the commit that was reviewed, which a code host needs to place an upload.</summary>
internal sealed record SarifVersionControl
{
    public SarifVersionControl(string repositoryUri, string revisionId)
    {
        RepositoryUri = repositoryUri;
        RevisionId = revisionId;
    }

    public string RepositoryUri { get; }

    public string RevisionId { get; }
}