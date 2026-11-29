using CF.Core.Setup;

namespace CF.Tests.Review.Support;

/// <summary>
/// One semantic analyzer component version check case for <see cref="DoctorTests"/>.
/// </summary>
internal sealed class MeaningVersionCase : INamedCase
{
    public string Name { get; init; }

    public bool HookExists { get; init; }

    public string ComponentVersion { get; init; }

    public DoctorOutcome Outcome { get; init; }
}