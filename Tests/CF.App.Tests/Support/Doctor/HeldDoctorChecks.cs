using System.Threading.Tasks;
using CF.Core.Setup;

namespace CF.App.Tests.Support.Doctor;

/// <summary>
/// The diagnosis for a test of two checks that overlap: the first one waits for the test, the second one says it has begun and then
/// waits too, and a check of the billing folder answers at once with its own report.
/// </summary>
internal sealed class HeldDoctorChecks
{
    private readonly FakeDoctorService _doctor;
    private readonly TaskCompletionSource _firstHeld;
    private readonly TaskCompletionSource _held;
    private readonly TaskCompletionSource _entered;

    public HeldDoctorChecks(FakeDoctorService doctor, TaskCompletionSource firstHeld, TaskCompletionSource held, TaskCompletionSource entered)
    {
        _doctor = doctor;
        _firstHeld = firstHeld;
        _held = held;
        _entered = entered;
    }

    public DoctorReport Answer(string folder)
    {
        if(folder == "/work/billing")
            return FakeDoctorService.Report(heading: "2 checks fail");

        if(_doctor.Folders.Count == 1)
            _firstHeld.Task.Wait();

        if(!_held.Task.IsCompleted && _doctor.Folders.Count > 1)
        {
            _entered.TrySetResult();
            _held.Task.Wait();
        }

        return FakeDoctorService.Report(hookFails: true);
    }
}