using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace CF.App.Shell;

internal sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
    }

    private MainWindowViewModel? Model
    {
        get
        {
            return DataContext as MainWindowViewModel;
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if(Model == null || !e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;

        switch(e.Key)
        {
            case Key.D1:
                Model.ShowRules();
                e.Handled = true;
                break;
            case Key.D2:
                Model.ShowReview();
                e.Handled = true;
                break;
            case Key.N:
                Model.ShowRules();
                Model.Rules.NewRule();
                e.Handled = true;
                break;
            case Key.S:
                Model.Rules.SaveOpenRule();
                e.Handled = true;
                break;
            case Key.F:
                Model.ShowRules();
                RulesScreen.FocusSearch();
                e.Handled = true;
                break;
        }
    }
}
