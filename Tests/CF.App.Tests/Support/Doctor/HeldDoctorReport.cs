using System.Threading.Tasks;
using CF.Core.Setup;

namespace CF.App.Tests.Support.Doctor;

/// <summary>
/// The diagnosis that says it has begun and then waits for the test before it reports a failing hook.
/// </summary>
internal sealed class HeldDoctorReport
{
    private readonly TaskCompletionSource _entered;
    private readonly TaskCompletionSource _held;

    public HeldDoctorReport(TaskCompletionSource entered, TaskCompletionSource held)
    {
        _entered = entered;
        _held = held;
    }

    public DoctorReport Answer(string folder)
    {
        _entered.TrySetResult();
        _held.Task.Wait();
        return FakeDoctorService.Report(hookFails: true);
    }
}