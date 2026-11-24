using CF.App.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Exemptions;

/// <summary>
/// The Exemptions screen: empty for now, in the frame of the five screens. F5 is its "again", which does nothing yet.
/// </summary>
internal sealed partial class ExemptionsViewModel : ObservableObject, IScreenModel
{
    [RelayCommand]
    private static void Again()
    {
    }
}
