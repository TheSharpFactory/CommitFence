namespace CF.App.Tests.Support;

/// <summary>
/// A severity word of the settings file and how many rules of the sample use it.
/// </summary>
internal sealed class StrictnessWordCount
{
    public string Word { get; init; }

    public int Count { get; init; }
}