using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace CF.App.Exemptions;

/// <summary>
/// The panel "By rule". Its rules are one tab stop; Up and Down move between them.
/// </summary>
internal sealed partial class ExemptionRulesPanel : UserControl
{
    public ExemptionRulesPanel()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Bubble);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        var step = e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : 0;

        if(step == 0 || e.Handled)
            return;

        var stops = VisibleRuleButtons(this);
        var at = FindFocusedIndex(stops);

        if(at < 0)
            return;

        stops[Math.Clamp(at + step, 0, stops.Count - 1)].Focus(NavigationMethod.Directional);
        e.Handled = true;
    }

    private static List<Button> VisibleRuleButtons(Visual root)
    {
        var stops = new List<Button>();

        foreach(var visual in root.GetVisualDescendants())
        {
            if(visual is Button button && button.Classes.Contains("exrule") && button.IsEffectivelyVisible)
                stops.Add(button);
        }

        return stops;
    }

    private static int FindFocusedIndex(List<Button> stops)
    {
        for(var i = 0; i < stops.Count; i++)
        {
            if(stops[i].IsFocused)
                return i;
        }

        return -1;
    }
}