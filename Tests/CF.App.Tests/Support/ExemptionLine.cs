namespace CF.App.Tests.Support;

/// <summary>
/// One place where a rule is set aside, as the Exemptions screen is drawn with it: the file and line, the rule and the
/// reason written there, which is null when there is none.
/// </summary>
internal sealed class ExemptionLine
{
    public string File { get; init; }

    public int Line { get; init; }

    public string Rule { get; init; }

    public string Reason { get; init; }
}