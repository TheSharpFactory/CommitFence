namespace CF.Tests.Review.Support;

/// <summary>
/// One SDK version and rollForward marker case for <see cref="DoctorTests"/>.
/// </summary>
internal sealed class SdkMarkersCase : INamedCase
{
    public string Name { get; init; }

    public string GlobalJson { get; init; }

    public int VersionLine { get; init; }

    public int RollForwardLine { get; init; }
}