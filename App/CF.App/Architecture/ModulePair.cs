namespace CF.App.Architecture;

/// <summary>A use between modules, independent of how many places in the code make that use.</summary>
internal readonly record struct ModulePair
{
    public ModulePair(string from, string to)
    {
        From = from;
        To = to;
    }

    public string From { get; }

    public string To { get; }
}