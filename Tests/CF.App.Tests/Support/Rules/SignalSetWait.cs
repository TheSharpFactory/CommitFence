using System.Threading;
using Xunit;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// A wait, off the interface's thread, until a signal is set or the test is cancelled.
/// </summary>
internal sealed class SignalSetWait
{
    private readonly ManualResetEventSlim _signal;

    public SignalSetWait(ManualResetEventSlim signal)
    {
        _signal = signal;
    }

    public void Run()
    {
        _signal.Wait(TestContext.Current.CancellationToken);
    }
}