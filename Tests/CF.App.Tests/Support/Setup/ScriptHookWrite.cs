using System;
using CF.Core.Setup;
using Xunit;

namespace CF.App.Tests.Support.Setup;

/// <summary>
/// The writing of the CommitFence line into a hook script that Doctor is asked to do, and the diagnosis that follows it: the
/// script is the one the test names, and the diagnosis passes once the line has been written.
/// </summary>
internal sealed class ScriptHookWrite
{
    private readonly string _script;
    private readonly string _worktreeRoot;

    public ScriptHookWrite(string script, string worktreeRoot)
    {
        _script = script;
        _worktreeRoot = worktreeRoot;
        ActiveScript = script;
    }

    /// <summary>
    /// The script the diagnosis finds the hook in; the test changes it to move the hook.
    /// </summary>
    public string ActiveScript { get; set; }

    /// <summary>
    /// Whether the line has been written.
    /// </summary>
    public bool Added { get; private set; }

    /// <summary>
    /// Writes the line into the script and checks that it is the script that was named.
    /// </summary>
    /// <param name="folder">The folder of the repository.</param>
    /// <param name="addition">The line to add and where.</param>
    /// <returns>A report of a write that went well, naming the worktree root.</returns>
    public SetupReport Add(string folder, HookAddition addition)
    {
        Assert.Equal(_script, addition.ShownPath);
        Added = true;

        return new SetupReport(Array.Empty<string>(), false) { WorktreeRoot = _worktreeRoot };
    }

    /// <summary>
    /// The diagnosis of the folder, with the hook in the active script.
    /// </summary>
    /// <param name="folder">The folder the diagnosis is asked about.</param>
    /// <returns>The report of the hook, passing once the line has been added.</returns>
    public DoctorReport Report(string folder)
    {
        return FakeDoctorService.HookSetupReport(new HookSetupSample
        {
            Folder = folder,
            Added = Added,
            Script = ActiveScript
        });
    }
}