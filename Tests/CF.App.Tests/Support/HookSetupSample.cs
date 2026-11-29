namespace CF.App.Tests.Support;

/// <summary>
/// What the Doctor report about the pre-push hook is made from: the folder, whether the line of CommitFence is in the hook,
/// whether Git manages the hook, the path of the hook's script, and whether the folder has a Lefthook file.
/// </summary>
internal sealed class HookSetupSample
{
    public string Folder { get; init; }

    public bool Added { get; init; }

    public bool Managed { get; init; }

    public string Script { get; init; } = ".husky/pre-push";

    public bool HasLefthookConfig { get; init; }
}