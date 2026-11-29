using CF.Core.Setup;

namespace CF.Tests.Review.Support;

/// <summary>
/// One configured program version comparison case for <see cref="DoctorTests"/>.
/// </summary>
internal sealed class ProgramFloorCase : INamedCase
{
    public string Name { get; init; }

    public bool Configured { get; init; }

    public bool Exists { get; init; }

    public string Version { get; init; }

    public DoctorOutcome Outcome { get; init; }

    public string Found { get; init; }
}