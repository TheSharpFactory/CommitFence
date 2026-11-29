namespace CF.Tests.Rules.Support;

/// <summary>
/// One <c>.editorconfig</c> listing test case for <see cref="FileRulesTests"/>.
/// </summary>
internal sealed class ConfigListingCase
{
    public string Name { get; init; }

    public bool IsDenied { get; init; }

    public string Expected { get; init; }
}