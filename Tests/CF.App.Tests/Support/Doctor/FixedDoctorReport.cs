using CF.Core.Setup;

namespace CF.App.Tests.Support.Doctor;

/// <summary>
/// The diagnosis the Doctor screen is given to run: every folder gets the one report this holds.
/// </summary>
internal sealed class FixedDoctorReport
{
    private readonly DoctorReport _report;

    public FixedDoctorReport(DoctorReport report)
    {
        _report = report;
    }

    public DoctorReport Answer(string folder)
    {
        return _report;
    }
}