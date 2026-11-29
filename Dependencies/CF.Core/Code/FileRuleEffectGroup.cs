using System.Collections.Generic;

namespace CF.Core.Code;

/// <summary>
/// One effect's narrower settings of a file rule, grouped while keeping source order.
/// </summary>
internal sealed class FileRuleEffectGroup
{
    private readonly List<FileRulePlace> _places = new List<FileRulePlace>();

    public FileRuleEffectGroup(string effect)
    {
        Effect = effect;
    }

    public string Effect { get; }

    public IReadOnlyList<FileRulePlace> Places
    {
        get { return _places; }
    }

    public void Add(FileRulePlace place)
    {
        _places.Add(place);
    }
}