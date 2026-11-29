namespace CF.Tests.Rules.Support;

/// <summary>
/// One direction editing test case for <see cref="StructureEditingTests"/>.
/// </summary>
internal sealed class DirectionEditCase
{
    public string Name { get; init; }

    public string ListKey { get; init; }

    public bool AllowList { get; init; }

    public string From { get; init; }

    public string To { get; init; }

    public bool Permit { get; init; }

    public int ExpectedCount { get; init; }
}