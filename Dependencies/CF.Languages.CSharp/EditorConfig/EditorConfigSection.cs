namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// The active .editorconfig section name and the 1-based line number of its section header.
/// </summary>
internal sealed class EditorConfigSection
{
    public EditorConfigSection(string name, int headerLine)
    {
        Name = name;
        HeaderLine = headerLine;
    }

    public string Name { get; }

    public int HeaderLine { get; }
}