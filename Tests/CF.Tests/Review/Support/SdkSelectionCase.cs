namespace CF.Tests.Review.Support;

/// <summary>
/// One SDK selection explanation case for <see cref="DoctorTests"/>.
/// </summary>
internal sealed class SdkSelectionCase : INamedCase
{
    public string Name { get; init; }

    public string GlobalJson { get; init; }

    public bool Selected { get; init; }

    public string Found { get; init; }
}