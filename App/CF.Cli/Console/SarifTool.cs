namespace CF.Cli.Console;

internal sealed record SarifTool
{
    public SarifTool(SarifDriver driver)
    {
        Driver = driver;
    }

    public SarifDriver Driver { get; }
}