using System;
using System.Threading;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// The scan of the tests: it answers what the test sets, on the thread that reads, and can be held there until the test lets it go.
/// </summary>
internal sealed class FakeExemptionService : IExemptionService
{
    public Func<ExemptionScan> Answer { get; set; } = ExemptionSamples.Picture;

    /// <summary>
    /// When set, a scan waits for it before it answers.
    /// </summary>
    public ManualResetEventSlim Gate { get; set; }

    public int Scans { get; private set; }

    public ExemptionScan Scan(string folder, bool withLines, CancellationToken cancellationToken)
    {
        Scans++;

        if(Gate != null)
            Gate.Wait(cancellationToken);

        return Answer();
    }
}