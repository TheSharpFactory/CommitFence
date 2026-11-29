using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CF.App.Parts;
using CF.App.Shell;
using CF.Core.Services;

namespace CF.App.Dashboard;

/// <summary>Connects the chart and rule lists to the Dashboard's actions.</summary>
internal sealed partial class DashboardView : UserControl
{
    private DashboardViewModel _model;
    private readonly EmptyBlock _empty;
    private readonly TurningRing _busy = new TurningRing
    {
        Width = 24,
        Height = 24,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    public DashboardView()
    {
        InitializeComponent();
        _empty = (EmptyBlock)Resources["DashboardEmpty"];
        _empty.Heading = StatsReport.EmptyHeading;
        _empty.Lead = StatsReport.EmptySentence;
        Frame.SizeChanged += OnFrameSizeChanged;
        SideColumn.SizeChanged += OnSideColumnSizeChanged;
        Chart.DayChosen += OnDayChosen;
        NeverList.AddHandler(KeyDownEvent, OnRuleKey, RoutingStrategies.Tunnel);
        BrokenList.AddHandler(KeyDownEvent, OnRuleKey, RoutingStrategies.Tunnel);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if(_model != null)
            _model.PropertyChanged -= OnModelChanged;

        _model = DataContext as DashboardViewModel;
        if(_model != null)
            _model.PropertyChanged += OnModelChanged;

        _empty.ButtonCommand = _model != null ? _model.ReviewNowCommand : null;
        Present();
    }

    private void OnFrameSizeChanged(object sender, SizeChangedEventArgs e)
    {
        FitToWidth();
    }

    private void OnSideColumnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        SizeMainColumn();
    }

    private void OnDayChosen(int day)
    {
        if(_model != null)
            _model.ChooseDay(day);
    }

    private void OnOpenDoctor(object sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);

        if(topLevel != null && topLevel.DataContext is MainWindowViewModel shell)
            shell.ShowDoctor();
    }

    private void OnModelChanged(object sender, PropertyChangedEventArgs e)
    {
        if(string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(DashboardViewModel.BusyRing))
            Present();
    }

    private void Present()
    {
        var panel = _model != null && _model.HasReviews ? SideColumn : null;

        if(!ReferenceEquals(Frame.Panel, panel))
            Frame.Panel = panel;

        if(panel != null)
            FlattenPanelSurface();

        SizeMainColumn();

        if(_model != null && _model.IsEmpty)
        {
            Frame.Empty = _empty;
        }
        else
        {
            Frame.Empty = _model != null && _model.BusyRing ? _busy : null;
        }

        Frame.Sheet.IsVisible = Frame.Empty == null || (_model != null && _model.IsEmpty && _model.HasNotice);
    }

    /// <summary>
    /// The two panels are cards of their own, 16 apart, on the page: the frame's surface round them keeps no colour and no room.
    /// A style of this view cannot take them from the frame's own style, so they are set on the surface itself.
    /// </summary>
    private void FlattenPanelSurface()
    {
        var surface = FindPanelSurface(SideColumn);

        if(surface == null || surface.Padding == default)
            return;

        surface.Padding = new Thickness(0);
        surface.Bind(Border.BackgroundProperty, surface.GetResourceObservable("page"));
    }

    private static Border FindPanelSurface(Visual child)
    {
        foreach(var visual in child.GetVisualAncestors())
        {
            if(visual is Border border && border.Classes.Contains("panelsurface"))
                return border;
        }

        return null;
    }

    private void FitToWidth()
    {
        FlattenPanelSurface();
        Chart.TwoColumns = PageLayout.IsTwoPanes(PageLayout.WindowWidthOf(Frame.Bounds.Width));
        SizeMainColumn();
    }

    private void SizeMainColumn()
    {
        MainColumn.MinHeight = Frame.IsOnePane || Frame.Panel == null ? 0 : SideColumn.Bounds.Height;
    }

    private void OnRuleKey(object sender, KeyEventArgs e)
    {
        var list = sender as ListBox;

        if(e.Key != Key.Enter || list == null)
            return;

        var row = RowFor(e.Source);

        if(row == null)
            row = list.SelectedItem as DashboardRuleRow;

        if(_model != null)
            _model.OpenRule(row);

        e.Handled = true;
    }

    private void OnRuleTap(object sender, TappedEventArgs e)
    {
        if(_model != null)
            _model.OpenRule(RowFor(e.Source));
    }

    private static DashboardRuleRow RowFor(object source)
    {
        var control = source as Control;

        if(control == null)
            return null;

        var item = control as ListBoxItem;

        if(item == null)
            item = control.FindAncestorOfType<ListBoxItem>();

        if(item == null)
            return null;

        var row = item.Content as DashboardRuleRow;

        return row != null ? row : item.DataContext as DashboardRuleRow;
    }

    private void OnShowNever(object sender, RoutedEventArgs e)
    {
        FocusList(NeverList);
    }

    private void OnShowBroken(object sender, RoutedEventArgs e)
    {
        FocusList(BrokenList);
    }

    private static void FocusList(ListBox list)
    {
        var work = new DashboardListFocusWork(list);

        Dispatcher.UIThread.Post(work.Run, DispatcherPriority.Loaded);
    }
}