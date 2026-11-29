using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CF.App.Parts;
using CF.Core.Collections;

namespace CF.App.Architecture;

/// <summary>
/// Every direction written out: one group per layer, the top first, and in it one row per module with the modules it may
/// use as tokens. A use that breaks a direction is a red token, first in its row. The list does not edit; a row chooses
/// its module, and the list has one tab stop (the chosen module's row) that the arrow keys move.
/// Choosing a module only restyles the old and the new row (and the tokens that name them). The rows are made again only
/// when the structure changes, and each layer and each row is made when it comes near the visible part of the screen: until
/// then a place of about its height stands there, so a graph of hundreds of modules costs only what is looked at.
/// </summary>
internal sealed class DirectionList : UserControl
{
    private static double RowHeight { get; } = 36;

    private readonly StackPanel _stack = new StackPanel();
    private readonly Dictionary<string, DirectionListRow> _rows = new Dictionary<string, DirectionListRow>(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Border>> _tokensOf = new Dictionary<string, List<Border>>(StringComparer.Ordinal);
    private readonly List<DirectionListPlace> _layers = new List<DirectionListPlace>();
    private ArchitectureViewModel _model;
    private object _shownReport;
    private object _shownLayers;
    private object _shownBreaches;
    private string _selected = string.Empty;
    private bool _onePane;

    public DirectionList()
    {
        Content = _stack;
    }

    public void Show(ArchitectureViewModel model, bool onePane)
    {
        var same = model != null && IsVisible && _rows.Count > 0 && ReferenceEquals(_model, model) && _onePane == onePane &&
            ReferenceEquals(_shownReport, model.Report) && ReferenceEquals(_shownLayers, model.Layers) && ReferenceEquals(_shownBreaches, model.ActiveBreaches);

        _model = model;
        _onePane = onePane;
        if(same)
        {
            Choose(model.SelectedName);
            return;
        }

        var hadFocus = HasFocusedRow();

        _stack.Children.Clear();
        _rows.Clear();
        _tokensOf.Clear();
        _layers.Clear();
        _shownReport = null;
        if(model == null || !IsVisible)
            return;

        _shownReport = model.Report;
        _shownLayers = model.Layers;
        _shownBreaches = model.ActiveBreaches;
        _selected = model.SelectedName;
        Lay(model);
        if(_rows.TryGetValue(_selected, out var chosen))
        {
            Make(chosen);
            if(hadFocus)
                FocusRow(chosen);
        }
    }

    // A place for each layer, each holding a place for each of its rows; nothing is drawn yet.
    private void Lay(ArchitectureViewModel model)
    {
        var rank = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = model.Layers.Order;
        var uses = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var breaks = Breaches(model);

        for(var i = 0; i < order.Count; i++)
        {
            rank.Add(order[i], i);
        }

        foreach(var edge in model.Directions)
        {
            AddUse(uses, edge.From, edge.To);
        }

        var byRank = new ModuleRank(rank);

        for(var i = 0; i < model.Layers.Rows.Count; i++)
        {
            var rows = new List<DirectionListRow>();
            var height = 0d;

            foreach(var name in model.Layers.Rows[i])
            {
                var row = new DirectionListRow(name, i, UsesOf(uses, name), UsesOf(breaks, name));
                var draw = new DirectionRowDrawing(this, model, row);

                StableSort.Sort(row.Uses, byRank.Compare);
                row.Place = new DirectionListPlace(draw.Build, Estimate(row.Uses.Concat(row.Broken).ToList()));
                _rows.Add(row.Name, row);
                rows.Add(row);
                height += row.Place.Height + 2;
            }

            var layer = new DirectionLayerDrawing(this, i, rows);
            var place = new DirectionListPlace(layer.Build, height + 22);

            _layers.Add(place);
            _stack.Children.Add(place);
        }
    }

    private bool HasFocusedRow()
    {
        foreach(var row in _rows.Values)
        {
            if(row.Button != null && row.Button.IsFocused)
                return true;
        }

        return false;
    }

    // The chosen module changes: the old and the new row, and the tokens that name either, are restyled where they stand.
    private void Choose(string name)
    {
        if(string.CompareOrdinal(name, _selected) == 0)
            return;

        var hadFocus = HasFocusedRow();
        var old = _selected;

        _selected = name;
        DecorateModule(old, false);
        DecorateModule(name, true);

        if(_rows.TryGetValue(name, out var now))
        {
            Make(now);
            if(hadFocus)
                FocusRow(now);
        }
    }

    private void DecorateModule(string module, bool chosen)
    {
        if(_rows.TryGetValue(module, out var row) && row.Button != null)
            Decorate(row, chosen);

        if(!_tokensOf.TryGetValue(module, out var tokens))
            return;

        foreach(var token in tokens)
        {
            StyleToken(token, chosen);
        }
    }

    // The row, and the layer that holds it, are made now (the chosen module must be there to take the keyboard).
    private void Make(DirectionListRow row)
    {
        _layers[row.Layer].Make();
        row.Place.Make();
    }

    private static void FocusRow(DirectionListRow row)
    {
        Dispatcher.UIThread.Post(row.Focus, DispatcherPriority.Loaded);
    }

    /// <summary>The distinct uses that break a direction, by the module that holds them.</summary>
    private static Dictionary<string, List<string>> Breaches(ArchitectureViewModel model)
    {
        var breaks = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var seen = new HashSet<ModulePair>();

        foreach(var breach in model.ActiveBreaches)
        {
            if(seen.Add(new ModulePair(breach.FromModule, breach.ToModule)))
                AddUse(breaks, breach.FromModule, breach.ToModule);
        }

        return breaks;
    }

    private static void AddUse(Dictionary<string, List<string>> groups, string from, string to)
    {
        if(!groups.TryGetValue(from, out var targets))
        {
            targets = new List<string>();
            groups.Add(from, targets);
        }

        targets.Add(to);
    }

    private static List<string> UsesOf(Dictionary<string, List<string>> groups, string name)
    {
        var copy = new List<string>();

        if(groups.TryGetValue(name, out var targets))
            copy.AddRange(targets);

        return copy;
    }

    private static Border Hairline()
    {
        var line = new Border { Height = 1, Margin = new Thickness(0, 4) };

        line.Bind(Border.BackgroundProperty, line.GetResourceObservable("line"));
        return line;
    }

    public Control Group(int layer, List<DirectionListRow> members)
    {
        var label = ArchitectureVisuals.Text($"Layer {layer + 1}", "type-meta", "ink-2");

        label.VerticalAlignment = VerticalAlignment.Top;
        var rows = new StackPanel { Spacing = 2 };

        foreach(var row in members)
        {
            rows.Children.Add(row.Place);
        }

        var group = (Control)null;

        if(_onePane)
        {
            label.Margin = new Thickness(14, 8, 0, 2);
            group = new StackPanel { Children = { label, rows } };
        }
        else
        {
            label.Margin = new Thickness(2, 13, 0, 0);
            rows.Margin = new Thickness(0, 4);
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("72,*"), ColumnSpacing = 8 };

            Grid.SetColumn(rows, 1);
            grid.Children.Add(label);
            grid.Children.Add(rows);
            group = grid;
        }

        return layer == 0 ? group : new StackPanel { Children = { Hairline(), group } };
    }

    public Panel Row(DirectionListRow row, EventHandler<RoutedEventArgs> choose)
    {
        var name = row.Name;
        var button = new Button
        {
            Height = double.NaN,
            MinHeight = RowHeight,
            Padding = new Thickness(14, 5, 8, 5),
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            IsTabStop = false,
            Tag = name,
            Classes = { "cf", "quiet", "arch-row" },
            Content = RowContent(row)
        };

        AutomationProperties.SetName(button, Sentence(name, row.Uses, row.Broken));
        button.Click += choose;
        button.KeyDown += OnRowKey;
        var shell = new Border { CornerRadius = new CornerRadius(10), Child = button };
        var bar = ArchitectureVisuals.Fill("here", 4, double.NaN, 2);

        bar.HorizontalAlignment = HorizontalAlignment.Left;
        bar.Margin = new Thickness(4, 8, 0, 8);
        bar.IsHitTestVisible = false;
        bar.IsVisible = false;
        row.Button = button;
        row.Shell = shell;
        row.Bar = bar;
        Decorate(row, string.CompareOrdinal(name, _selected) == 0);
        return new Panel { Children = { shell, bar } };
    }

    // The height a row will have, as near as can be told before it is made: how many lines its tokens take.
    private double Estimate(List<string> names)
    {
        if(names.Count == 0)
            return RowHeight;

        var room = Math.Max(200, (Bounds.Width > 0 ? Bounds.Width : 700) - (_onePane ? 190 : 360));
        var width = 0d;

        foreach(var name in names)
        {
            width += (name.Length * 7.5) + 24;
        }

        var average = (width / names.Count) + 6;
        var lines = Math.Ceiling(names.Count / Math.Max(1, Math.Floor(room / average)));

        return Math.Max(RowHeight, (lines * 32) + 10);
    }

    private static void Decorate(DirectionListRow row, bool chosen)
    {
        row.Button.IsTabStop = chosen;
        row.Button.Classes.Set("chosen", chosen);
        row.Bar.IsVisible = chosen;
        if(row.Shadow != null)
            row.Shadow.Dispose();

        row.Shadow = null;
        if(chosen)
        {
            row.Shadow = row.Shell.Bind(Border.BoxShadowProperty, row.Shell.GetResourceObservable("shadow-raised"));
        }
        else
        {
            row.Shell.ClearValue(Border.BoxShadowProperty);
        }
    }

    private static string Sentence(string name, List<string> uses, List<string> broken)
    {
        var text = name + (uses.Count == 0 ? " may use no module" : " may use " + string.Join(", ", uses));

        return broken.Count == 0 ? text : text + "; it uses " + string.Join(", ", broken) + ", which breaks a direction";
    }

    private Grid RowContent(DirectionListRow row)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(_onePane ? "144,*" : "168,*"), ColumnSpacing = 12 };

        grid.Children.Add(NameOf(row.Name, row.Broken.Count > 0));
        var tokens = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };

        Grid.SetColumn(tokens, 1);
        foreach(var other in row.Broken)
        {
            tokens.Children.Add(BreakToken(other));
        }

        foreach(var use in row.Uses)
        {
            var token = Token(use, string.CompareOrdinal(use, _selected) == 0);

            tokens.Children.Add(token);
            if(!_tokensOf.TryGetValue(use, out var named))
            {
                named = new List<Border>();
                _tokensOf.Add(use, named);
            }

            named.Add(token);
        }

        if(tokens.Children.Count == 0)
        {
            var none = ArchitectureVisuals.Text("Uses no module", "type-meta", "ink-2");

            none.Margin = new Thickness(0, 4, 0, 0);
            tokens.Children.Add(none);
        }

        grid.Children.Add(tokens);
        return grid;
    }

    private static Grid NameOf(string name, bool holdsBreach)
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
        var token = new Border { Height = 26, CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 0) };

        token.Bind(Border.BackgroundProperty, token.GetResourceObservable("page"));
        token.Child = ArchitectureVisuals.Text(name, "code", "ink");
        StyleToken(token, ofChosen);
        return token;
    }

    // The token's edge and its type, in the chosen module's style or the plain one; the token itself stays.
    private static void StyleToken(Border token, bool ofChosen)
    {
        token.BorderThickness = new Thickness(ofChosen ? 1.5 : 1);
        token.Bind(Border.BorderBrushProperty, token.GetResourceObservable(ofChosen ? "ink" : "line-strong"));
        if(token.Child is TextBlock text)
            text.Bind(ThemeProperty, text.GetResourceObservable(ofChosen ? "code-strong" : "code"));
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

    private void OnRowKey(object sender, KeyEventArgs e)
    {
        if(_model == null)
            return;

        var order = _model.Layers.Order.ToList();
        var at = order.IndexOf(_model.SelectedName);
        var target = (int?)null;

        if(e.Key == Key.Up)
        {
            target = at - 1;
        }
        else if(e.Key == Key.Down)
        {
            target = at + 1;
        }
        else if(e.Key == Key.Home)
        {
            target = 0;
        }
        else if(e.Key == Key.End)
        {
            target = order.Count - 1;
        }

        if(!target.HasValue)
            return;

        e.Handled = true;
        if(target >= 0 && target < order.Count)
            _model.Choose(order[target.Value]);
    }
}