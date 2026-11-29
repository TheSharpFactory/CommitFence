using System;
using System.Collections.Generic;

namespace CF.Core.Setup;

/// <summary>
/// What a hook script holds and how adding the CommitFence line would change it. A record, because each step of the
/// reading copies it with what that step found.
/// </summary>
internal sealed record HookEdit
{
    public HookEdit(string path, HookKind kind)
    {
        Path = path;
        Kind = kind;
    }

    /// <summary>The full path of the script that would be edited.</summary>
    public string Path { get; init; }

    /// <summary>Which hook the script is.</summary>
    public HookKind Kind { get; init; }

    /// <summary>The full path of the script Git runs. Always set: it differs from the edited one behind a wrapper.</summary>
    public string GitPath { get; init; }

    /// <summary>The edited script's path as the reader is shown it, relative to the work folder. Always set.</summary>
    public string ShownPath { get; init; }

    /// <summary>Whether the script is one of Husky's.</summary>
    public bool IsHusky { get; init; }

    public byte[] Original { get; init; }

    public string Updated { get; init; }

    public int InsertionLine { get; init; }

    public IReadOnlyList<string> Lines { get; init; } = Array.Empty<string>();

    public int ReviewIndex { get; init; } = -1;

    public string Manager { get; init; }

    public string ManualReason { get; init; }

    public bool RunsGitLfs { get; init; }

    public bool HasReviewLine
    {
        get
        {
            if(ReviewIndex < 0)
                return false;

            var command = Lines[ReviewIndex].Trim();

            return HookScript.StopsHook(command, HookScript.ArgumentsEnd(command, Kind));
        }
    }
}