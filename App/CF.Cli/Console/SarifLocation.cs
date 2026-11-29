namespace CF.Cli.Console;

internal sealed record SarifLocation
{
    public SarifLocation(SarifPhysicalLocation physicalLocation)
    {
        PhysicalLocation = physicalLocation;
    }

    public SarifPhysicalLocation PhysicalLocation { get; }
}