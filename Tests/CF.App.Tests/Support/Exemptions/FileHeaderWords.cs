namespace CF.App.Tests.Support.Exemptions;

/// <summary>
/// What the header of a file on the Exemptions screen says: the count of its findings as it is shown, and the name a screen reader
/// says for the header. A record, so that two with the same values are equal.
/// </summary>
internal sealed record FileHeaderWords
{
    public FileHeaderWords(string findings, string spokenName)
    {
        Findings = findings;
        SpokenName = spokenName;
    }

    public string Findings { get; }

    public string SpokenName { get; }
}