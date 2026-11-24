using CF.App.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Dashboard;

/// <summary>
/// The Dashboard screen: empty for now, in the frame of the five screens. F5 is its "again", which does nothing yet.
/// </summary>
internal sealed partial class DashboardViewModel : ObservableObject, IScreenModel
{
    [RelayCommand]
    private static void Again()
    {
    }
}
