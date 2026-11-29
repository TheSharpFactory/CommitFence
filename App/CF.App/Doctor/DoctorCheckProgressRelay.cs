using System.Collections.Generic;

namespace CF.App.Doctor;

/// <summary>
/// Forwards check progress updates for one run to the owning doctor view model.
/// </summary>
internal sealed class DoctorCheckProgressRelay
{
    private readonly DoctorViewModel _owner;
    private readonly int _run;
    private readonly List<DoctorCheckViewModel> _rows;

    public DoctorCheckProgressRelay(DoctorViewModel owner, int run, List<DoctorCheckViewModel> rows)
    {
        _owner = owner;
        _run = run;
        _rows = rows;
    }

    public void Report(int active)
    {
        _owner.ReportProgress(_run, _rows, active);
    }
}