namespace CF.App.Architecture;

/// <summary>A module's sort keys during one sweep through the layers.</summary>
internal readonly struct ModulePlace
{
    public ModulePlace(string name, double mean, double previous)
    {
        Name = name;
        Mean = mean;
        Previous = previous;
    }

    public string Name { get; }

    public double Mean { get; }

    public double Previous { get; }
}