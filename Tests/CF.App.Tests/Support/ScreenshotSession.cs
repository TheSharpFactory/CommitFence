using System.Collections.Generic;
using CF.App.Shell;
using CF.Core.Code;
using CF.Core.Updates;

namespace CF.App.Tests.Support;

/// <summary>
/// What the pictures of every screen share while they are taken one after the other: where they are saved and in which theme, the
/// rules of .editorconfig the screens are given, the window and the host that draw them, the shell whose screens are drawn now,
/// and the release that the notice of an update announces.
/// </summary>
internal sealed class ScreenshotSession
{
    public string Folder { get; init; }

    public string Theme { get; init; }

    public IReadOnlyList<FileRule> FileRules { get; init; }

    public MainWindow Window { get; init; }

    public ViewHost Host { get; init; }

    /// <summary>
    /// The shell whose screens are drawn now; the pictures of the first screens use the review shell and the rest use a clean one.
    /// </summary>
    public ShellHost Shell { get; set; }

    /// <summary>
    /// The newer release that the notice of an update announces, with its notes.
    /// </summary>
    public UpdateCheckResult WaitingUpdate { get; } = FakeUpdater.Available(Samples.WaitingVersion, "The app\n\n### The app\n\n- **Rules** keep their order.\n- Settings shows what the strictness does.\n\n### Fixes\n\n- A review of a folder with no commit says so.\n\n### Downloads\n\n| a | b |");
}