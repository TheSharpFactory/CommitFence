using System.Threading;
using System.Threading.Tasks;
using CF.Core.Setup;

namespace CF.App.Tests.Support.Setup;

/// <summary>
/// A start of settings that is held on the thread that runs it until the test lets it go, counts how often it was begun, and
/// tells the test when it was first begun.
/// </summary>
internal sealed class HeldSetupStart
{
    private readonly TaskCompletionSource _entered;
    private readonly ManualResetEventSlim _release;
    private readonly SetupReport _report;
    private int _starts;

    public HeldSetupStart(TaskCompletionSource entered, ManualResetEventSlim release, SetupReport report)
    {
        _entered = entered;
        _release = release;
        _report = report;
    }

    /// <summary>
    /// How many times the start was begun.
    /// </summary>
    public int Starts
    {
        get { return Volatile.Read(ref _starts); }
    }

    /// <summary>
    /// Begins the start of settings in a folder and holds it until it is released.
    /// </summary>
    /// <param name="folder">The folder the settings are started in.</param>
    /// <returns>The one report this holds.</returns>
    public SetupReport Report(string folder)
    {
        if(Interlocked.Increment(ref _starts) == 1)
            _entered.SetResult();

        _release.Wait();

        return _report;
    }
}