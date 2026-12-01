namespace CF.Analysis.Fixing;

/// <summary>
/// A type that C# writes in two ways: with a keyword and with its .NET name, as the compiler lists them.
/// </summary>
internal sealed class SpecialName
{
    public SpecialName(string keyword, string netName, string documentationId)
    {
        Keyword = keyword;
        NetName = netName;
        DocumentationId = documentationId;
    }

    /// <summary>The keyword, such as int.</summary>
    public string Keyword { get; }

    /// <summary>The simple .NET name, such as Int32.</summary>
    public string NetName { get; }

    /// <summary>The documentation id the compiler gives the type, such as T:System.Int32.</summary>
    public string DocumentationId { get; }
}