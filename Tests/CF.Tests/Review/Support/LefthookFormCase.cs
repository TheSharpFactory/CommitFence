namespace CF.Tests.Review.Support;

/// <summary>
/// One existing lefthook form test case for <see cref="DoctorHookTests"/>.
/// </summary>
internal sealed class LefthookFormCase : INamedCase
{
    public string Name { get; init; }

    public string Form { get; init; }

    public string OtherEntry { get; init; }

    public string Indent { get; init; }

    public string EntryName { get; init; }

    public bool Parallel { get; init; }
}