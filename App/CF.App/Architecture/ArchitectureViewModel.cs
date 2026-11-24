using CF.App.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Architecture;

/// <summary>
/// The Architecture screen: empty for now, in the frame of the five screens. F5 is its "again", which does nothing yet.
/// </summary>
internal sealed partial class ArchitectureViewModel : ObservableObject, IScreenModel
{
    [RelayCommand]
    private static void Again()
    {
    }
}
