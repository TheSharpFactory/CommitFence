using CF.App.Doctor;

namespace CF.App.Tests.Support.Doctor;

/// <summary>
/// The condition a test waits for after a check of the Doctor screen is started: the screen is not checking any more.
/// </summary>
internal sealed class DoctorNotChecking
{
    private readonly DoctorViewModel _doctor;

    public DoctorNotChecking(DoctorViewModel doctor)
    {
        _doctor = doctor;
    }

    public bool IsMet()
    {
        return !_doctor.IsChecking;
    }
}