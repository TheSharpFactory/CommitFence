using System.Threading;
using System.Threading.Tasks;
using CF.Core.Setup;

namespace CF.App.Tests.Support.Setup;

/// <summary>
/// The writing of the line into a hook that is held on the thread that runs it until the test lets it go, and then ends with the
/// report the test gives.
/// </summary>
internal sealed class HeldSetupAdd
{
    private readonly TaskCompletionSource _entered;
    private readonly ManualResetEventSlim _release;
    private readonly SetupReport _report;

    public HeldSetupAdd(TaskCompletionSource entered, ManualResetEventSlim release, SetupReport report)
    {
        _entered = entered;
        _release = release;
        _report = report;
    }

    /// <summary>
    /// Begins the write and holds it until it is released.
    /// </summary>
    /// <param name="folder">The folder of the repository.</param>
    /// <param name="addition">The line to add and where.</param>
    /// <returns>The one report this holds.</returns>
    public SetupReport Add(string folder, HookAddition addition)
    {
        _entered.SetResult();
        _release.Wait();

        return _report;
    }
}