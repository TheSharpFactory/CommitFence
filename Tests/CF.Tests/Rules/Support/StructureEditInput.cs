namespace CF.Tests.Rules.Support;

/// <summary>
/// Inputs passed to <c>StructureService</c> by <see cref="StructureEditingTests"/>.
/// </summary>
internal sealed class StructureEditInput
{
    public string Action { get; init; }

    public string Name { get; init; }

    public string Value { get; init; }
}