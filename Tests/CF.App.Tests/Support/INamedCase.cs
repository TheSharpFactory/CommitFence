namespace CF.App.Tests.Support;

/// <summary>
/// A named test case in a theory's case table.
/// </summary>
internal interface INamedCase
{
    string Name { get; }
}