using System;
using CF.Core.Setup;

namespace CF.App.Tests.Support;

/// <summary>
/// The hook of the pictures of Doctor and of the setup screens: whether CommitFence has been added to it, whether Git manages it,
/// and what the diagnosis and the writing of the line answer for that.
/// </summary>
internal sealed class HookPictureScenario
{
    private readonly DateTimeOffset _checkedAt;
    private readonly string _worktreeRoot;

    public HookPictureScenario(DateTimeOffset checkedAt, string worktreeRoot)
    {
        _checkedAt = checkedAt;
        _worktreeRoot = worktreeRoot;
    }

    /// <summary>
    /// Whether the line has been added to the hook.
    /// </summary>
    public bool Added { get; set; }

    /// <summary>
    /// Whether Git manages the hook.
    /// </summary>
    public bool Managed { get; set; }

    /// <summary>
    /// The diagnosis of a folder, two minutes later and a little quicker once the line has been added.
    /// </summary>
    /// <param name="path">The folder the diagnosis is asked about.</param>
    /// <returns>The report of the hook as it is now.</returns>
    public DoctorReport Report(string path)
    {
        return FakeDoctorService.HookSetupReport(new HookSetupSample
        {
            Folder = path,
            Added = Added,
            Managed = Managed,
            HasLefthookConfig = true
        }) with
        {
            CheckedAt = Added ? _checkedAt.AddMinutes(2) : _checkedAt,
            Duration = TimeSpan.FromSeconds(Added ? 1.2 : 1.3)
        };
    }

    /// <summary>
    /// Writes the line into the hook and remembers that it was written.
    /// </summary>
    /// <param name="folder">The folder of the repository.</param>
    /// <param name="addition">The line to add and where.</param>
    /// <returns>A report of a write that went well, naming the worktree root.</returns>
    public SetupReport Add(string folder, HookAddition addition)
    {
        Added = true;

        return new SetupReport(Array.Empty<string>(), false) { WorktreeRoot = _worktreeRoot };
    }
}