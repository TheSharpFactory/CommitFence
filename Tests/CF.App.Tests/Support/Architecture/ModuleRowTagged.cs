using Avalonia.Controls;

namespace CF.App.Tests.Support.Architecture;

/// <summary>
/// A row of the list of every direction, shown or not, that stands for the module of the given name.
/// </summary>
internal sealed class ModuleRowTagged
{
    private readonly string _name;

    public ModuleRowTagged(string name)
    {
        _name = name;
    }

    public bool Matches(Button button)
    {
        return button.Classes.Contains("arch-row") && string.CompareOrdinal((string)button.Tag, _name) == 0;
    }
}