using CF.Analysis.Fixing;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A plain form written for a test: it is there for a kind and writes nothing.
/// </summary>
internal sealed class StubPlainForm : IPlainForm
{
    public StubPlainForm(string kind)
    {
        Kind = kind;
    }

    public string Kind { get; }

    public WriteResult WriteWithout(Place place)
    {
        return WriteResult.Refused("a stub writes nothing");
    }
}