using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CF.App.Parts;

namespace CF.App.Shell;

internal sealed partial class MainWindow : Window
{
    private static readonly FrozenDictionary<Key, Screen> _screenKeys = new Dictionary<Key, Screen>
    {
        [Key.D1] = Screen.Rules,
        [Key.NumPad1] = Screen.Rules,
        [Key.D2] = Screen.Review,
        [Key.NumPad2] = Screen.Review,
        [Key.D3] = Screen.Dashboard,
        [Key.NumPad3] = Screen.Dashboard,
        [Key.D4] = Screen.Exemptions,
        [Key.NumPad4] = Screen.Exemptions,
        [Key.D5] = Screen.Architecture,
        [Key.NumPad5] = Screen.Architecture,
        [Key.D6] = Screen.Settings,
        [Key.NumPad6] = Screen.Settings,
        [Key.D7] = Screen.Doctor,
        [Key.NumPad7] = Screen.Doctor
    }.ToFrozenDictionary();

    private MainWindowViewModel _model;

    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        Opened += OnOpened;
        Activated += OnActivated;
        DataContextChanged += OnDataContextChanged;
    }

    /// <summary>
    /// The window is up: the updates learn how to restart the app and open a page, then look for a newer version.
    /// </summary>
    private void OnOpened(object sender, EventArgs e)
    {
        if(Model == null)
            return;

        Model.Updates.StartAndExit = StartAndExit;
        Model.Updates.OpenUri = OpenUri;
        Model.Updates.Start();
    }

    private void OnActivated(object sender, EventArgs e)
    {
        if(Model != null)
            Model.RefreshFolder();
    }

    private void OnDataContextChanged(object sender, EventArgs e)
    {
        if(_model != null)
            _model.PropertyChanging -= OnModelChanging;

        _model = Model;
        if(_model != null)
            _model.PropertyChanging += OnModelChanging;
    }

    private void OnModelChanging(object sender, PropertyChangingEventArgs e)
    {
        if(e.PropertyName != nameof(MainWindowViewModel.CurrentScreen) || FocusManager == null)
            return;

        var focused = FocusManager.GetFocusedElement() as Control;

        if(focused == null)
            return;

        if(!focused.GetVisualAncestors().Contains(Notice) && !focused.GetVisualAncestors().Contains(SettingsScreen))
            return;

        var restore = new FocusRestoreWork(this, focused);

        Dispatcher.UIThread.Post(restore.Run, DispatcherPriority.Loaded);
    }

    public void RestoreFocusAfterScreenChange(Control focused)
    {
        if(focused.IsEffectivelyVisible)
            return;

        if(FocusManager != null && FocusManager.GetFocusedElement() is Control current && current.IsEffectivelyVisible)
            return;

        var stop = FirstStop(Rail);

        if(stop != null)
            stop.Focus(NavigationMethod.Tab);
    }

    private bool StartAndExit(ProcessStartInfo startInfo)
    {
        try
        {
            using(Process.Start(startInfo))
            {
            }
        }
        catch(Exception exception) when(exception is Win32Exception || exception is InvalidOperationException)
        {
            return false;
        }

        Close();
        return true;
    }

    private async Task OpenUri(Uri uri)
    {
        await Launcher.LaunchUriAsync(uri);
    }

    private MainWindowViewModel Model
    {
        get
        {
            return DataContext as MainWindowViewModel;
        }
    }

    /// <summary>
    /// Ctrl+1 to Ctrl+7 open the screens in the rail's order, F5 does the "again" of a screen that has one, F6 moves between the
    /// regions of the window.
    /// </summary>
    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if(Model == null)
            return;

        if(e.Key == Key.F5 && Model.CurrentModel != null)
        {
            var again = Model.CurrentModel.AgainCommand;

            if(again.CanExecute(null))
                again.Execute(null);

            e.Handled = true;
            return;
        }

        if(e.Key == Key.F6)
        {
            MoveToNextRegion(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
            e.Handled = true;
            return;
        }

        if(!e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;

        var screen = ScreenOfKey(e.Key);

        if(screen.HasValue)
        {
            Model.CurrentScreen = screen.Value;
            e.Handled = true;
            return;
        }

        switch(e.Key)
        {
            case Key.N:
                Model.ShowRules();
                Model.Rules.NewRule();
                e.Handled = true;
                break;
            case Key.S:
                Model.Rules.SaveOpenRule();
                e.Handled = true;
                break;
            case Key.U:
                UpdateNow();
                e.Handled = true;
                break;
            case Key.F:
                OpenSearch();
                e.Handled = true;
                break;
        }
    }

    /// <summary>
    /// Ctrl+F goes to the search of the screen that has one beside it: Exemptions, or else Rules.
    /// </summary>
    private void OpenSearch()
    {
        if(Model == null)
            return;

        if(Model.CurrentScreen == Screen.Exemptions)
        {
            ExemptionsScreen.FocusSearch();
            return;
        }

        Model.ShowRules();
        RulesScreen.FocusSearch();
    }

    /// <summary>
    /// Ctrl+U is "Update now" while a button of that name shows, in the notice or on Settings.
    /// </summary>
    private void UpdateNow()
    {
        if(Model == null || !(Model.ShowsSettings ? Model.Settings.Status.ShowsUpdateNow : Model.Updates.ShowsUpdateNow))
            return;

        if(Model.Updates.UpdateNowCommand.CanExecute(null))
            Model.Updates.UpdateNowCommand.Execute(null);
    }

    private static Screen? ScreenOfKey(Key key)
    {
        return _screenKeys.TryGetValue(key, out var screen) ? screen : null;
    }

    /// <summary>
    /// The screen that is in view.
    /// </summary>
    private Control ScreenInView()
    {
        var screen = Model != null ? Model.CurrentScreen : Screen.Rules;

        switch(screen)
        {
            case Screen.Rules:
                return RulesScreen;
            case Screen.Review:
                return ReviewScreen;
            case Screen.Dashboard:
                return DashboardScreen;
            case Screen.Exemptions:
                return ExemptionsScreen;
            case Screen.Architecture:
                return ArchitectureScreen;
            case Screen.Settings:
                return SettingsScreen;
            case Screen.Doctor:
                return DoctorScreen;
            default:
                throw new ArgumentOutOfRangeException(nameof(Model));
        }
    }

    /// <summary>
    /// The regions F6 visits, in order: the rail, the screen head, the main column, the panel (for a screen in the frame of the five;
    /// Rules and Review are one region), and the update notice while there is one.
    /// </summary>
    private List<Control> Regions()
    {
        var regions = new List<Control> { Rail };
        var screen = ScreenInView();
        var frame = FindScreenFrame(screen);

        if(frame != null)
        {
            regions.AddRange(frame.Regions);
        }
        else
        {
            regions.Add(screen);
        }

        if(Notice.IsEffectivelyVisible)
            regions.Add(Notice);

        return regions;
    }

    /// <summary>
    /// F6: the keyboard goes to the first stop of the next region that has one (Shift+F6 to the previous).
    /// </summary>
    private void MoveToNextRegion(int step)
    {
        var regions = Regions();
        var targets = new List<RegionFocusStop>();

        foreach(var region in regions)
        {
            var stop = FirstStop(region);

            if(stop != null)
                targets.Add(new RegionFocusStop(region, stop));
        }

        if(targets.Count == 0)
            return;

        var focused = FocusManager != null ? FocusManager.GetFocusedElement() as Visual : null;
        var at = FindFocusedRegion(targets, focused);
        var next = at < 0 ? (step > 0 ? 0 : targets.Count - 1) : (at + step + targets.Count) % targets.Count;

        targets[next].Target.Focus(NavigationMethod.Tab);
    }

    /// <summary>
    /// The first thing in a region that takes the keyboard: the chosen item of the rail, or the first stop inside.
    /// </summary>
    private Control FirstStop(Control region)
    {
        if(ReferenceEquals(region, Rail))
        {
            var selected = Rail.ContainerFromIndex(Rail.SelectedIndex) as Control;

            return selected != null ? selected : Rail;
        }

        foreach(var visual in region.GetVisualDescendants())
        {
            if(visual is Control control && control.Focusable && control.IsTabStop && control.IsEffectivelyEnabled && control.IsEffectivelyVisible)
                return control;
        }

        return null;
    }

    private static ScreenFrame FindScreenFrame(Visual screen)
    {
        foreach(var visual in screen.GetVisualDescendants())
        {
            if(visual is ScreenFrame frame)
                return frame;
        }

        return null;
    }

    private static int FindFocusedRegion(List<RegionFocusStop> targets, Visual focused)
    {
        if(focused == null)
            return -1;

        for(var i = 0; i < targets.Count; i++)
        {
            var region = targets[i].Region;

            if(ReferenceEquals(focused, region) || focused.GetVisualAncestors().Contains(region))
                return i;
        }

        return -1;
    }
}