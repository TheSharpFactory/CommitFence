namespace CF.Core.Review;

/// <summary>Identifies a build diagnostic at one source place so a matching code-rule finding replaces it.</summary>
internal readonly record struct DiagnosticPlace
{
    public string RuleId { get; init; }

    public string File { get; init; }

    public int Line { get; init; }

    public int Column { get; init; }

    public string Message { get; init; }
}