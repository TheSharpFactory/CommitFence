using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;

namespace CF.App.Architecture;

/// <summary>One module's row and the controls needed to restyle it once it has been drawn.</summary>
internal sealed class DirectionListRow
{
    public DirectionListRow(string name, int layer, List<string> uses, List<string> broken)
    {
        Name = name;
        Layer = layer;
        Uses = uses;
        Broken = broken;
    }

    public string Name { get; }

    public int Layer { get; }

    public List<string> Uses { get; }

    public List<string> Broken { get; }

    public DirectionListPlace Place { get; set; }

    public Button Button { get; set; }

    public Border Shell { get; set; } = new Border();

    public Border Bar { get; set; } = new Border();

    public IDisposable Shadow { get; set; }

    public void Focus()
    {
        if(Button == null)
            return;

        Button.Focus(NavigationMethod.Directional);

        if(Button != null)
            Button.BringIntoView();
    }
}