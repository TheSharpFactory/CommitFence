using System;
using CF.Core.Services;
using CF.Core.Setup;

namespace CF.App.Doctor;

/// <summary>
/// Runs the doctor checks for one repository folder on a background thread.
/// </summary>
internal sealed class DoctorCheckWork
{
    private readonly IDoctorService _doctor;
    private readonly string _path;
    private readonly IProgress<int> _progress;

    public DoctorCheckWork(IDoctorService doctor, string path, IProgress<int> progress)
    {
        _doctor = doctor;
        _path = path;
        _progress = progress;
    }

    public DoctorReport Run()
    {
        return _doctor.Check(_path, _progress);
    }
}