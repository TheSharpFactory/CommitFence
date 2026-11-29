using System;
using System.Threading;
using System.Threading.Tasks;
using CF.Core.Setup;
using Xunit;

namespace CF.App.Tests.Support.Setup;

/// <summary>
/// The writing of the CommitFence line into the husky hook that Doctor is asked to do, held on the thread that runs it until
/// the test lets it go, and the diagnosis that follows it, which passes once the line has been written.
/// </summary>
internal sealed class HeldHookWrite
{
    private readonly TaskCompletionSource _entered;
    private readonly ManualResetEventSlim _release;
    private int _writes;
    private bool _added;

    public HeldHookWrite(TaskCompletionSource entered, ManualResetEventSlim release)
    {
        _entered = entered;
        _release = release;
    }

    /// <summary>
    /// How many times a write was begun.
    /// </summary>
    public int Writes
    {
        get { return Volatile.Read(ref _writes); }
    }

    /// <summary>
    /// Whether the line has been written.
    /// </summary>
    public bool Added
    {
        get { return Volatile.Read(ref _added); }
    }

    /// <summary>
    /// Begins the write, holds it until it is released, checks the line it was given and records that it was written.
    /// </summary>
    /// <param name="folder">The folder of the repository.</param>
    /// <param name="addition">The line to add and where.</param>
    /// <returns>A report of a write that went well.</returns>
    public SetupReport Add(string folder, HookAddition addition)
    {
        if(Interlocked.Increment(ref _writes) == 1)
            _entered.SetResult();

        _release.Wait();

        Assert.Equal(".husky/pre-push", addition.ShownPath);
        Assert.Equal(2, addition.After.Line);
        Volatile.Write(ref _added, true);

        return new SetupReport(Array.Empty<string>(), false);
    }

    /// <summary>
    /// The diagnosis of the folder.
    /// </summary>
    /// <param name="folder">The folder the diagnosis is asked about.</param>
    /// <returns>The report of the hook, passing once the line has been added.</returns>
    public DoctorReport Report(string folder)
    {
        return FakeDoctorService.HookSetupReport(new HookSetupSample
        {
            Folder = folder,
            Added = Added
        });
    }
}