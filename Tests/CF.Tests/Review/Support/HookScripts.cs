using CF.Core.Setup;

namespace CF.Tests.Review.Support;

/// <summary>
/// Sample pre-push hook scripts shared across Doctor test classes.
/// </summary>
internal static class HookScripts
{
    public static string FirstHookScript { get; } = "#!/bin/sh\n" + HookLine.PrePush + "\n";

    public static string LateHookScript { get; } = "#!/bin/sh\n# Git LFS\ngit lfs pre-push\n" + HookLine.PrePush + "\n";

    public static string LateShellHookScript { get; } = "#!/bin/sh\n# Local checks\n./check\n" + HookLine.PrePush + "\n";

    public static string NoStopHookScript { get; } = "#!/bin/sh\n\"$(git config --get commitfence.path)\" review --hook pre-push \"$@\"\nexit 0\n";
}