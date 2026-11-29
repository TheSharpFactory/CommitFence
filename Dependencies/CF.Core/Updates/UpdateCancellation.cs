using System;
using System.Threading;

namespace CF.Core.Updates;

/// <summary>
/// Cancel for an update: it works until the files start being replaced, never after. Cancel and the start of the
/// swap go through one atomic state, so they cannot both win: either the update stops with the program unchanged, or
/// Cancel is refused because the files are already being replaced.
/// </summary>
public sealed class UpdateCancellation : IDisposable
{
    private static int Running { get; } = 0;
    private static int Cancelled { get; } = 1;
    private static int Replacing { get; } = 2;

    private readonly CancellationTokenSource _source = new CancellationTokenSource();
    private int _state;

    /// <summary>
    /// The token the update's steps watch.
    /// </summary>
    public CancellationToken Token
    {
        get { return _source.Token; }
    }

    /// <summary>
    /// Whether Cancel stopped the update.
    /// </summary>
    public bool IsCancelled
    {
        get { return Volatile.Read(ref _state) == Cancelled; }
    }

    /// <summary>
    /// Stops the update; false when the files are already being replaced (too late).
    /// </summary>
    /// <returns>True when the update is cancelled, false when the files are already being replaced.</returns>
    public bool TryCancel()
    {
        if(Interlocked.CompareExchange(ref _state, Cancelled, Running) != Running)
            return Volatile.Read(ref _state) == Cancelled;

        _source.Cancel();
        return true;
    }

    /// <summary>
    /// The installer's point of no return: false when the update was cancelled first.
    /// </summary>
    /// <returns>True when the files may be replaced now, false when the update was cancelled first.</returns>
    public bool TryBeginReplacing()
    {
        return Interlocked.CompareExchange(ref _state, Replacing, Running) == Running;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _source.Dispose();
    }
}