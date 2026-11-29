using CF.Core.Rules;

namespace CF.App.Settings;

/// <summary>
/// Puts back the strictness the file held before a change, when the file is still at the revision that change left.
/// </summary>
internal sealed class UndoStrictnessWrite : IStrictnessWrite
{
    private readonly Strictness _before;

    public UndoStrictnessWrite(Strictness before, string revision)
    {
        _before = before;
        UndoRevision = revision;
    }

    public string Word
    {
        get { return null; }
    }

    public string UndoRevision { get; }

    public Strictness Apply(Strictness current)
    {
        return _before;
    }
}