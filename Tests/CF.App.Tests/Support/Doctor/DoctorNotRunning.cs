using CF.App.Doctor;

namespace CF.App.Tests.Support.Doctor;

/// <summary>
/// The condition a test waits for after the Doctor screen starts its checks: they are not running any more.
/// </summary>
internal sealed class DoctorNotRunning
{
    private readonly DoctorViewModel _doctor;

    public DoctorNotRunning(DoctorViewModel doctor)
    {
        _doctor = doctor;
    }

    public bool IsMet()
    {
        return !_doctor.IsRunning;
    }
}