namespace CF.Cli.Console;

internal sealed record SarifArtifactLocation
{
    public SarifArtifactLocation(string uri, string uriBaseId)
    {
        Uri = uri;
        UriBaseId = uriBaseId;
    }

    public string Uri { get; }

    public string UriBaseId { get; }
}