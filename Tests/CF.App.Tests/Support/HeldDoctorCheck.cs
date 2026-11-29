using System.Threading;
using System.Threading.Tasks;
using CF.Core.Setup;

namespace CF.App.Tests.Support;

/// <summary>
/// The diagnosis that says it has begun and then waits for the test before it reports that every check passes.
/// </summary>
internal sealed class HeldDoctorCheck
{
    private readonly TaskCompletionSource _entered;
    private readonly ManualResetEventSlim _held;

    public HeldDoctorCheck(TaskCompletionSource entered, ManualResetEventSlim held)
    {
        _entered = entered;
        _held = held;
    }

    /// <summary>
    /// Begins the diagnosis of a folder and holds it until the test lets it go.
    /// </summary>
    /// <param name="folder">The folder the diagnosis is asked about.</param>
    /// <returns>The report in which every check passes.</returns>
    public DoctorReport Answer(string folder)
    {
        _entered.SetResult();
        _held.Wait();

        return FakeDoctorService.Report();
    }
}