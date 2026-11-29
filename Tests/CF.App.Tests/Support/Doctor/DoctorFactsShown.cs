using CF.App.Doctor;

namespace CF.App.Tests.Support.Doctor;

/// <summary>
/// The condition a test waits for after the Doctor screen is shown: the facts of the report are there.
/// </summary>
internal sealed class DoctorFactsShown
{
    private readonly DoctorViewModel _doctor;

    public DoctorFactsShown(DoctorViewModel doctor)
    {
        _doctor = doctor;
    }

    public bool IsMet()
    {
        return _doctor.HasFacts;
    }
}