using CF.Core.Setup;

namespace CF.Tests.Review.Support;

/// <summary>
/// One pre-push hook check case for <see cref="DoctorHookTests"/>.
/// </summary>
internal sealed class HookLineCheckCase : INamedCase
{
    public string Name { get; init; }

    public string Script { get; init; }

    public DoctorOutcome Outcome { get; init; }

    public string Found { get; init; }

    public int? Line { get; init; }
}