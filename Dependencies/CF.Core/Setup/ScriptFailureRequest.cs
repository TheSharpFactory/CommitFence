namespace CF.Core.Setup;

/// <summary>
/// What a failing hook script check needs to build its result: the hook, the line in question, what was found, what to
/// do about it and what the failure does to the review.
/// </summary>
internal sealed class ScriptFailureRequest
{
    public HookEdit Edit { get; init; }

    public int? Line { get; init; }

    public DoctorText Found { get; init; }

    public DoctorText Fix { get; init; }

    public DoctorImpact Impact { get; init; }
}