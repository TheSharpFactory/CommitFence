using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace CF.App.Architecture;

/// <summary>The diagram gives the selected module the keyboard and draws the layout's paths underneath the buttons.</summary>
internal sealed class ModuleDiagram : UserControl
{
    // The rows' numbers stand in a strip 16 wide at the left, 12 before the canvas; the strip does not scroll with the canvas.
    private static double StripWidth { get; } = 16;
    private static double StripGap { get; } = 12;
    private static double NumberDrop { get; } = 9;
    private static double ArrowHalf { get; } = 4.5;
    private static double ArrowLength { get; } = 8;

    private readonly Canvas _canvas = new Canvas();
    private readonly Canvas _numbers = new Canvas { Width = StripWidth };
    private readonly ScrollViewer _scroll;
    private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>(StringComparer.Ordinal);
    private ArchitectureViewModel _model;
    private DiagramLayout _layout;

    public ModuleDiagram()
    {
        _scroll = new ScrollViewer
        {
            Content = _canvas,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            AllowAutoHide = false
        };
        var frame = new Grid { ColumnDefinitions = new ColumnDefinitions { new ColumnDefinition(StripWidth, GridUnitType.Pixel), new ColumnDefinition(StripGap, GridUnitType.Pixel), new ColumnDefinition(1, GridUnitType.Star) } };

        Grid.SetColumn(_scroll, 2);
        frame.Children.Add(_numbers);
        frame.Children.Add(_scroll);
        Content = frame;
        SizeChanged += OnSizeChanged;
    }

    public event Action<bool> WidthNeeded;

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if(args.WidthChanged)
            Draw();
    }

    public void Show(ArchitectureViewModel model)
    {
        _model = model;
        if(IsVisible)
            Draw();
    }

    private double Viewport
    {
        get { return Bounds.Width - StripWidth - StripGap; }
    }

    private void Draw()
    {
        var selected = _model == null ? null : _model.Selected;

        if(selected == null || Viewport <= 0)
            return;

        var hadFocus = HasFocusedModule();

        _canvas.Children.Clear();
        _buttons.Clear();

        _layout = new DiagramLayout(new DiagramLayoutParts
        {
            Layers = _model.Layers,
            Chosen = selected.Name,
            Directions = _model.Directions,
            Viewport = Viewport
        });
        _canvas.Width = _layout.Width;
        _canvas.Height = _layout.Height;
        AddNumbers(_layout);
        foreach(var line in _layout.Lines)
        {
            AddLine(line);
        }

        var linked = new HashSet<string>(StringComparer.Ordinal);

        foreach(var line in _layout.Lines)
        {
            linked.Add(line.Direction.From);
            linked.Add(line.Direction.To);
        }

        foreach(var box in _layout.Boxes.Values)
        {
            AddModule(box, string.CompareOrdinal(box.Name, selected.Name) == 0, linked.Contains(box.Name));
        }

        var widthNeeded = WidthNeeded;

        if(widthNeeded != null)
            widthNeeded(_layout.Width > Viewport + .5);
        var chosen = _buttons[selected.Name];

        if(hadFocus)
            chosen.Focus(NavigationMethod.Directional);

        if(_layout.Width > Viewport + .5)
        {
            var scroll = new DiagramModuleScroll(_canvas, _scroll, chosen);

            Dispatcher.UIThread.Post(scroll.Centre, DispatcherPriority.Loaded);
        }
    }

    private void AddNumbers(DiagramLayout layout)
    {
        _numbers.Children.Clear();
        _numbers.Height = layout.Height;
        foreach(var layer in layout.Layers)
        {
            var number = ArchitectureVisuals.Text(layer.Number.ToString(CultureInfo.InvariantCulture), "type-meta", layer.HoldsChosen ? "ink" : "ink-2");

            number.FontFeatures = FontFeatureCollection.Parse("tnum");
            number.FontWeight = layer.HoldsChosen ? FontWeight.SemiBold : FontWeight.Normal;
            number.IsHitTestVisible = false;
            AutomationProperties.SetAccessibilityView(number, AccessibilityView.Raw);
            Canvas.SetLeft(number, 0);
            Canvas.SetTop(number, layer.Top + NumberDrop);
            _numbers.Children.Add(number);
        }
    }

    private bool HasFocusedModule()
    {
        foreach(var button in _buttons.Values)
        {
            if(button.IsFocused)
                return true;
        }

        return false;
    }

    private void AddModule(ModuleBox box, bool current, bool linked)
    {
        var button = new Button { Width = box.Width, Height = DiagramLayout.BoxHeight, IsTabStop = current, Tag = box.Name, Padding = new Thickness(10, 0) };

        button.Classes.Add("cf");
        button.Classes.Add("arch-module");
        button.Classes.Set("current", current);
        button.Classes.Set("unlinked", !current && !linked);
        AutomationProperties.SetName(button, $"{box.Name}, layer {box.Row + 1}");
        var content = ArchitectureVisuals.Text(box.Name, current || linked ? "code-strong" : "code", "ink");

        content.HorizontalAlignment = HorizontalAlignment.Center;
        button.Content = content;
        Canvas.SetLeft(button, box.X);
        Canvas.SetTop(button, box.Y);
        button.Click += OnModuleClick;
        button.KeyDown += OnModuleKey;
        _buttons.Add(box.Name, button);
        _canvas.Children.Add(button);
    }

    private void OnModuleClick(object sender, RoutedEventArgs e)
    {
        if(_model != null && sender is Button button && button.Tag is string name)
            _model.Choose(name);
    }

    private void OnModuleKey(object sender, KeyEventArgs e)
    {
        var horizontal = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0;
        var vertical = e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0;

        if(horizontal == 0 && vertical == 0)
            return;

        if(_model != null && _layout != null)
        {
            var nearest = _layout.Nearest(_model.SelectedName, horizontal, vertical);

            if(nearest != null)
                _model.Choose(nearest);
        }

        e.Handled = true;
    }

    private void AddLine(DiagramLine line)
    {
        var incoming = line.Kind == DiagramLineKind.Incoming;
        var brush = incoming ? "ink-2" : "ink";
        var path = new Path
        {
            Data = PathOf(line),
            StrokeThickness = incoming ? 1.75 : 2,
            StrokeJoin = PenLineJoin.Round,
            IsHitTestVisible = false
        };

        path.Bind(Shape.StrokeProperty, path.GetResourceObservable(brush));
        if(incoming)
            path.StrokeDashArray = new AvaloniaList<double> { 6 / 1.75, 3 / 1.75 };

        _canvas.Children.Add(path);
        AddArrow(line, brush);
    }

    /// <summary>The line's corners, each rounded by the line's radius (less where a run is too short for it).</summary>
    private static StreamGeometry PathOf(DiagramLine line)
    {
        var geometry = new StreamGeometry();

        using(var drawn = geometry.Open())
        {
            var points = line.Points;

            drawn.BeginFigure(new Point(points[0].X, points[0].Y), false);
            for(var i = 1; i < points.Count - 1; i++)
            {
                var corner = new Point(points[i].X, points[i].Y);
                var before = new Vector(points[i - 1].X - corner.X, points[i - 1].Y - corner.Y);
                var after = new Vector(points[i + 1].X - corner.X, points[i + 1].Y - corner.Y);

                if(before.Length == 0 || after.Length == 0)
                    continue;

                var radius = Math.Min(line.Radius, Math.Min(before.Length, after.Length) / 2);

                drawn.LineTo(corner + (before * (radius / before.Length)));
                drawn.QuadraticBezierTo(corner, corner + (after * (radius / after.Length)));
            }

            var last = points[points.Count - 1];

            drawn.LineTo(new Point(last.X, last.Y));
            drawn.EndFigure(false);
            return geometry;
        }
    }

    private void AddArrow(DiagramLine line, string brush)
    {
        var arrow = new Polygon { IsHitTestVisible = false };

        arrow.Bind(Shape.FillProperty, arrow.GetResourceObservable(brush));
        arrow.Points = ArrowPoints(line.Arrow);
        _canvas.Children.Add(arrow);
    }

    private static List<Point> ArrowPoints(DiagramArrow arrow)
    {
        var tip = arrow.Tip;

        switch(arrow.Pointing)
        {
            case ArrowPointing.Left:
                return new List<Point> { new Point(tip.X + ArrowLength, tip.Y - ArrowHalf), new Point(tip.X + ArrowLength, tip.Y + ArrowHalf), new Point(tip.X, tip.Y) };
            case ArrowPointing.Right:
                return new List<Point> { new Point(tip.X - ArrowLength, tip.Y - ArrowHalf), new Point(tip.X - ArrowLength, tip.Y + ArrowHalf), new Point(tip.X, tip.Y) };
            case ArrowPointing.Down:
                return new List<Point> { new Point(tip.X - ArrowHalf, tip.Y - ArrowLength), new Point(tip.X + ArrowHalf, tip.Y - ArrowLength), new Point(tip.X, tip.Y) };
            default:
                throw new InvalidOperationException("An arrow points left, right or down.");
        }
    }
}