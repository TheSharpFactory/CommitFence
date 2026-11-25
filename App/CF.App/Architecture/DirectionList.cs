using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CF.App.Parts;
using CF.Core.Ports;

namespace CF.App.Architecture;

/// <summary>
/// Every direction written out: one group per layer, the top first, and in it one row per module with the modules it may
/// use as tokens. A use that breaks a direction is a red token, first in its row. The list does not edit; a row chooses
/// its module, and the list has one tab stop (the chosen module's row) that the arrow keys move.
/// </summary>
internal sealed class DirectionList : UserControl
{
    private readonly StackPanel _stack = new StackPanel();
    private readonly Dictionary<string, Button> _rows = new Dictionary<string, Button>(StringComparer.Ordinal);
    private ArchitectureViewModel? _model;
    private bool _onePane;

    public DirectionList()
    {
        Content = _stack;
    }

    public void Show(ArchitectureViewModel? model, bool onePane)
    {
        _model = model;
        _onePane = onePane;
        var hadFocus = _rows.Values.Any(button => button.IsFocused);
        _stack.Children.Clear();
        _rows.Clear();
        if(model == null || !IsVisible)
            return;

        var rank = model.Layers.Order.Select((name, index) => (name, index)).ToDictionary(pair => pair.name, pair => pair.index, StringComparer.Ordinal);
        var uses = model.Directions.ToLookup(edge => edge.From, edge => edge.To, StringComparer.Ordinal);
        var breaks = Breaches(model);
        for(var layer = 0; layer < model.Layers.Rows.Count; layer++)
        {
            if(layer > 0)
                _stack.Children.Add(Hairline());

            _stack.Children.Add(Group(model, layer, uses, rank, breaks));
        }

        if(hadFocus && _rows.TryGetValue(model.SelectedName, out var chosen))
            Dispatcher.UIThread.Post(() =>
            {
                chosen.Focus(NavigationMethod.Directional);
                chosen.BringIntoView();
            }, DispatcherPriority.Loaded);
    }

    /// <summary>The distinct uses that break a direction, by the module that holds them.</summary>
    private static ILookup<string, string> Breaches(ArchitectureViewModel model)
    {
        return model.ActiveBreaches.Select(breach => (breach.FromModule, breach.ToModule)).Distinct()
            .ToLookup(pair => pair.FromModule, pair => pair.ToModule, StringComparer.Ordinal);
    }

    private static Border Hairline()
    {
        var line = new Border { Height = 1, Margin = new Thickness(0, 4) };
        line.Bind(Border.BackgroundProperty, line.GetResourceObservable("line"));
        return line;
    }

    private Control Group(ArchitectureViewModel model, int layer, ILookup<string, string> uses, Dictionary<string, int> rank, ILookup<string, string> breaks)
    {
        var label = ArchitectureVisuals.Text($"Layer {layer + 1}", "type-meta", "ink-2");
        label.VerticalAlignment = VerticalAlignment.Top;
        var rows = new StackPanel { Spacing = 2 };
        foreach(var name in model.Layers.Rows[layer])
            rows.Children.Add(Row(model, name, uses[name].OrderBy(use => rank.GetValueOrDefault(use)).ToList(), breaks[name].ToList()));

        if(_onePane)
        {
            label.Margin = new Thickness(14, 8, 0, 2);
            return new StackPanel { Children = { label, rows } };
        }

        label.Margin = new Thickness(2, 13, 0, 0);
        rows.Margin = new Thickness(0, 4);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("72,*"), ColumnSpacing = 8 };
        Grid.SetColumn(rows, 1);
        grid.Children.Add(label);
        grid.Children.Add(rows);
        return grid;
    }

    private Control Row(ArchitectureViewModel model, string name, List<string> uses, List<string> broken)
    {
        var chosen = name == model.SelectedName;
        var button = new Button
        {
            Height = double.NaN,
            MinHeight = 36,
            Padding = new Thickness(14, 5, 8, 5),
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            IsTabStop = chosen,
            Tag = name,
            Classes = { "cf", "quiet", "arch-row" },
            Content = RowContent(name, uses, broken, chosen, model.SelectedName)
        };
        button.Classes.Set("chosen", chosen);
        AutomationProperties.SetName(button, Sentence(name, uses, broken));
        button.Click += (_, _) => model.Choose(name);
        button.KeyDown += OnRowKey;
        _rows.Add(name, button);
        var shell = new Border { CornerRadius = new CornerRadius(10), Child = button };
        if(!chosen)
            return shell;

        shell.Bind(Border.BoxShadowProperty, shell.GetResourceObservable("shadow-raised"));
        var bar = ArchitectureVisuals.Fill("here", 4, double.NaN, 2);
        bar.HorizontalAlignment = HorizontalAlignment.Left;
        bar.Margin = new Thickness(4, 8, 0, 8);
        bar.IsHitTestVisible = false;
        return new Panel { Children = { shell, bar } };
    }

    private static string Sentence(string name, List<string> uses, List<string> broken)
    {
        var text = name + (uses.Count == 0 ? " may use no module" : " may use " + string.Join(", ", uses));
        return broken.Count == 0 ? text : text + "; it uses " + string.Join(", ", broken) + ", which breaks a direction";
    }

    private Control RowContent(string name, List<string> uses, List<string> broken, bool chosen, string selected)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(_onePane ? "144,*" : "168,*"), ColumnSpacing = 12 };
        grid.Children.Add(NameOf(name, broken.Count > 0));
        var tokens = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        Grid.SetColumn(tokens, 1);
        foreach(var other in broken)
            tokens.Children.Add(BreakToken(other));

        foreach(var use in uses)
            tokens.Children.Add(Token(use, use == selected));

        if(tokens.Children.Count == 0)
        {
            var none = ArchitectureVisuals.Text("Uses no module", "type-meta", "ink-2");
            none.Margin = new Thickness(0, 4, 0, 0);
            tokens.Children.Add(none);
        }

        grid.Children.Add(tokens);
        return grid;
    }

    private static Control NameOf(string name, bool holdsBreach)
    {
        var text = ArchitectureVisuals.Text(name, "code-strong", "ink");
        text.TextWrapping = TextWrapping.Wrap;
        var panel = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 6, MinHeight = 26, VerticalAlignment = VerticalAlignment.Top };
        if(holdsBreach)
        {
            var mark = new EffectMark { Width = 14, Height = 14, Kind = EffectKind.Block, VerticalAlignment = VerticalAlignment.Center, Classes = { "block" } };
            panel.Children.Add(mark);
        }

        Grid.SetColumn(text, 1);
        panel.Children.Add(text);
        if(!holdsBreach)
            panel.ColumnSpacing = 0;

        return panel;
    }

    /// <summary>A module a row may use: a small white token with the quiet edge; the chosen module's, edged in ink.</summary>
    private static Border Token(string name, bool ofChosen)
    {
        var token = new Border { Height = 26, CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 0), BorderThickness = new Thickness(ofChosen ? 1.5 : 1) };
        token.Bind(Border.BackgroundProperty, token.GetResourceObservable("page"));
        token.Bind(Border.BorderBrushProperty, token.GetResourceObservable(ofChosen ? "ink" : "line-strong"));
        token.Child = ArchitectureVisuals.Text(name, ofChosen ? "code-strong" : "code", "ink");
        return token;
    }

    /// <summary>A use that breaks a direction: red, with the stop sign, the name of the module it may not use, a rule and "Breaks".</summary>
    private static Border BreakToken(string name)
    {
        var token = new Border { Height = 26, CornerRadius = new CornerRadius(7), Padding = new Thickness(7, 0, 10, 0) };
        token.Bind(Border.BackgroundProperty, token.GetResourceObservable("block"));
        var mark = new EffectMark { Width = 14, Height = 14, Kind = EffectKind.Block, VerticalAlignment = VerticalAlignment.Center };
        mark.Bind(EffectMark.ShapeProperty, mark.GetResourceObservable("on-block"));
        mark.Bind(EffectMark.SignProperty, mark.GetResourceObservable("block"));
        var rule = ArchitectureVisuals.Fill("on-block", 1, 16, 0);
        rule.Margin = new Thickness(2, 0, 0, 0);
        rule.VerticalAlignment = VerticalAlignment.Center;
        var word = ArchitectureVisuals.Text("Breaks", "type-label", "on-block");
        token.Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { mark, ArchitectureVisuals.Text(name, "code-strong", "on-block"), rule, word }
        };
        return token;
    }

    private void OnRowKey(object? sender, KeyEventArgs e)
    {
        if(_model == null)
            return;

        var order = _model.Layers.Order.ToList();
        var at = order.IndexOf(_model.SelectedName);
        int? target = null;
        if(e.Key == Key.Up)
            target = at - 1;
        else if(e.Key == Key.Down)
            target = at + 1;
        else if(e.Key == Key.Home)
            target = 0;
        else if(e.Key == Key.End)
            target = order.Count - 1;

        if(target == null)
            return;

        e.Handled = true;
        if(target >= 0 && target < order.Count)
            _model.Choose(order[target.Value]);
    }
}
