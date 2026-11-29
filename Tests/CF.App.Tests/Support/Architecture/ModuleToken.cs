using Avalonia.Controls;

namespace CF.App.Tests.Support.Architecture;

/// <summary>
/// The token of a module in the list of every direction, shown or not: a border thicker than a hairline on its left whose only
/// text is the module's name.
/// </summary>
internal sealed class ModuleToken
{
    private readonly string _name;

    public ModuleToken(string name)
    {
        _name = name;
    }

    public bool Matches(Border border)
    {
        return border.BorderThickness.Left > 1 && HoldsOnlyTheName(border);
    }

    private bool HoldsOnlyTheName(Border border)
    {
        var texts = TextsWithin.Of(border);

        return texts.Count == 1 && string.CompareOrdinal(texts[0], _name) == 0;
    }
}