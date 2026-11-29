using Avalonia.Controls;

namespace CF.App.Doctor;

/// <summary>
/// The button focused on the Doctor screen before checks run again, so focus returns to it after the list rebuilds.
/// </summary>
internal sealed class DoctorCheckFocus
{
    public DoctorCheckFocus(Button button, DoctorCheckViewModel check, DoctorActionViewModel action)
    {
        Button = button;
        Check = check;
        Action = action;
    }

    public Button Button { get; }

    public DoctorCheckViewModel Check { get; }

    public DoctorActionViewModel Action { get; }
}