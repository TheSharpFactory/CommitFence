namespace CF.App.Tests.Support;

/// <summary>
/// What the app keeps about itself on this machine, in memory.
/// </summary>
internal sealed class MemoryMachineSettings : Core.Ports.IMachineSettings
{
    public string DataFolder { get; set; } = Samples.DataFolder;

    public bool ReduceMotion { get; set; }

    public void SaveReduceMotion(bool reduce)
    {
        ReduceMotion = reduce;
    }
}