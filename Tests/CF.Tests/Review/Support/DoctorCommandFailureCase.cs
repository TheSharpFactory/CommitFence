namespace CF.Tests.Review.Support;

/// <summary>
/// One failing doctor command output case for <see cref="DoctorTests"/>.
/// </summary>
internal sealed class DoctorCommandFailureCase : INamedCase
{
    public string Name { get; init; }

    public string Script { get; init; }

    public int Line { get; init; }

    public string Verdict { get; init; }
}