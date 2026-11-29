namespace CF.Cli.Console;

internal sealed record SarifPhysicalLocation
{
    public SarifPhysicalLocation(SarifArtifactLocation artifactLocation, SarifRegion region)
    {
        ArtifactLocation = artifactLocation;
        Region = region;
    }

    public SarifArtifactLocation ArtifactLocation { get; }

    public SarifRegion Region { get; }
}