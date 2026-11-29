namespace CF.Cli.Console;

/// <summary>The repository and the commit that was reviewed, which a code host needs to place an upload.</summary>
internal sealed record SarifVersionControl(string RepositoryUri, string RevisionId);