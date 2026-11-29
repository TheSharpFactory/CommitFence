using CF.App.Exemptions;

namespace CF.App.Tests.Support.Exemptions;

/// <summary>
/// The tally on a file of the Exemptions screen: its number and the words after it. A record, so that two with the same values are
/// equal.
/// </summary>
internal sealed record FileTally
{
    public FileTally(string number, string words)
    {
        Number = number;
        Words = words;
    }

    public string Number { get; }

    public string Words { get; }

    public static FileTally Of(ExemptionFileViewModel file)
    {
        return new FileTally(file.TallyNumber, file.TallyWords);
    }
}