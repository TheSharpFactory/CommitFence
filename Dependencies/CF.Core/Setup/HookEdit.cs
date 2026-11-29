using System;
using System.Collections.Generic;

namespace CF.Core.Setup;

internal sealed record HookEdit(string GitPath, string Path, string ShownPath, HookKind Kind, bool IsHusky)
{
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