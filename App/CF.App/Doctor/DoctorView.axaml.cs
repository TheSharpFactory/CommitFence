using System;
using System.ComponentModel;
using System.IO;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using CF.App.Parts;
using CF.App.Review;

namespace CF.App.Doctor;

/// <summary>
/// The Doctor screen: the verdict, the checks and the panel "This machine" in the frame. The window's launcher opens the files and pages of the fixes, and its clipboard takes the texts they copy.
/// </summary>
internal sealed partial class DoctorView : UserControl
{
    private static double PaneGap { get; } = 40;
    private static string AddingStatus { get; } = "Adding";

    private DoctorViewModel _model;
    private DoctorCheckFocus _focusBeforeCheck;

    public DoctorView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Frame.SizeChanged += OnFrameSizeChanged;
    }

    private void OnFrameSizeChanged(object sender, SizeChangedEventArgs e)
    {
        Fit();
    }

    private void OnDataContextChanged(object sender, EventArgs e)
    {
        if(_model != null)
        {
            _model.PropertyChanged -= OnModelChanged;
            _model.OpenFileRequested -= OnOpenFileRequested;
            _model.OpenFolderRequested -= OnOpenFolderRequested;
            _model.OpenWebRequested -= OnOpenWebRequested;
            _model.ChecksFinished -= OnChecksFinished;
            _model.ChecksStarting -= OnChecksStarting;
            _model.HookAdded -= OnHookAdded;
            _model.HookWriteFinished -= AnnounceHookStatus;
        }

        _focusBeforeCheck = null;
        _model = DataContext as DoctorViewModel;
        if(_model != null)
        {
            _model.PropertyChanged += OnModelChanged;
            _model.OpenFileRequested += OnOpenFileRequested;
            _model.OpenFolderRequested += OnOpenFolderRequested;
            _model.OpenWebRequested += OnOpenWebRequested;
            _model.ChecksFinished += OnChecksFinished;
            _model.ChecksStarting += OnChecksStarting;
            _model.HookAdded += OnHookAdded;
            _model.HookWriteFinished += AnnounceHookStatus;
            _model.Clipboard = new TopLevelClipboard(this);
        }

        Fit();
    }

    /// <summary>
    /// The panel stands only once a report has been read; in one pane it is 40 below the checks.
    /// </summary>
    private void OnModelChanged(object sender, PropertyChangedEventArgs e)
    {
        Fit();
        if(string.CompareOrdinal(e.PropertyName, nameof(DoctorViewModel.IsAdding)) != 0)
            return;

        if(_model != null && _model.IsAdding)
        {
            AnnounceHookStatus(AddingStatus);
        }
        else if(string.CompareOrdinal(AutomationProperties.GetName(GroupList), AddingStatus) == 0)
        {
            GroupList.ClearValue(AutomationProperties.NameProperty);
        }
    }

    private void Fit()
    {
        var hasReport = _model != null && _model.HasReport;
        var onePane = !PageLayout.IsTwoPanes(PageLayout.WindowWidthOf(Frame.Bounds.Width));

        Frame.Panel = hasReport ? MachinePanel : null;
        MachinePlace.Margin = new Thickness(0, onePane && hasReport ? PaneGap : 0, 0, 0);
    }

    private void OnChecksStarting()
    {
        var button = FocusedElement() as Button;

        if(button != null && (button == CheckAgainButton || GroupList.IsKeyboardFocusWithin))
        {
            _focusBeforeCheck = new DoctorCheckFocus(button, ContextOf<DoctorCheckViewModel>(button), ContextOf<DoctorActionViewModel>(button));
        }
        else
        {
            _focusBeforeCheck = null;
        }
    }

    private void OnChecksFinished()
    {
        var saved = _focusBeforeCheck;
        var focused = FocusedElement();

        _focusBeforeCheck = null;
        if(saved == null || !IsEffectivelyVisible || (focused != null && focused != saved.Button))
            return;

        if(saved.Check != null && saved.Action != null)
        {
            GroupList.UpdateLayout();
            var replacement = FindReplacementButton(saved.Check, saved.Action);

            if(replacement != null && replacement.Focus(NavigationMethod.Tab))
                return;
        }

        CheckAgainButton.Focus(NavigationMethod.Tab);
    }

    private Button FindReplacementButton(DoctorCheckViewModel check, DoctorActionViewModel action)
    {
        foreach(var descendant in GroupList.GetVisualDescendants())
        {
            var button = descendant as Button;

            if(button == null || !button.IsEffectivelyVisible)
                continue;

            var row = ContextOf<DoctorCheckViewModel>(button);

            if(row == null || string.CompareOrdinal(row.Group, check.Group) != 0 || string.CompareOrdinal(row.Title, check.Title) != 0)
                continue;

            var fix = ContextOf<DoctorActionViewModel>(button);

            if(fix != null && fix.Kind == action.Kind && string.CompareOrdinal(fix.Label, action.Label) == 0)
                return button;
        }

        return null;
    }

    private IInputElement FocusedElement()
    {
        var topLevel = TopLevel.GetTopLevel(this);

        if(topLevel == null || topLevel.FocusManager == null)
            return null;

        return topLevel.FocusManager.GetFocusedElement();
    }

    private ILauncher LauncherOf()
    {
        var topLevel = TopLevel.GetTopLevel(this);

        if(topLevel == null)
            return null;

        return topLevel.Launcher;
    }

    private void OnHookAdded()
    {
        if(IsEffectivelyVisible)
            CheckAgainButton.Focus(NavigationMethod.Tab);
    }

    private void AnnounceHookStatus(string message)
    {
        if(!GroupList.IsEffectivelyVisible)
            return;

        AutomationProperties.SetName(GroupList, message);
        ControlAutomationPeer.CreatePeerForElement(GroupList).RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, null, message);
    }

    private static T ContextOf<T>(Control control) where T : class
    {
        foreach(var ancestor in control.GetSelfAndVisualAncestors())
        {
            if(ancestor is Control ancestorControl && ancestorControl.DataContext is T match)
                return match;
        }

        return null;
    }

    private async void OnOpenFileRequested(string path, int? line)
    {
        var launcher = LauncherOf();

        if(launcher == null)
            return;

        if(!line.HasValue)
        {
            await launcher.LaunchFileInfoAsync(new FileInfo(path));
        }
        else
        {
            await SourceFileLauncher.OpenAsync(launcher, path, line.Value);
        }
    }

    private async void OnOpenWebRequested(string address)
    {
        var launcher = LauncherOf();

        if(launcher != null && Uri.TryCreate(address, UriKind.Absolute, out var uri))
            await launcher.LaunchUriAsync(uri);
    }

    private async void OnOpenFolderRequested(string path)
    {
        var launcher = LauncherOf();

        if(launcher != null)
            await launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
    }
}