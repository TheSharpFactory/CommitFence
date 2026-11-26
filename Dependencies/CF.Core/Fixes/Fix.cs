using CF.Core.Ports;

namespace CF.Core.Fixes;

/// <summary>A file-wide fix with its exact input, output and displayed patch.</summary>
public sealed class Fix
{
    /// <summary>Creates a preview for a single file in the repository.</summary>
    public Fix(RepositoryLocation repository, string file, string ruleId, byte[] before, byte[] after, string patch)
    {
        Repository = repository;
        File = file;
        RuleId = ruleId;
        Before = before.AsSpan().ToArray();
        After = after.AsSpan().ToArray();
        Patch = patch;
    }

    /// <summary>The repository the preview belongs to.</summary>
    public RepositoryLocation Repository { get; }

    /// <summary>The path of the file relative to the repository.</summary>
    public string File { get; }

    /// <summary>The rule this preview fixes.</summary>
    public string RuleId { get; }

    /// <summary>The reviewed bytes.</summary>
    public ReadOnlyMemory<byte> Before { get; }

    /// <summary>The complete fixed file.</summary>
    public ReadOnlyMemory<byte> After { get; }

    /// <summary>The complete unified diff as git printed it.</summary>
    public string Patch { get; }

    /// <summary>Explains the reach of the fix in a push or folder review.</summary>
    public string DescribeReach(bool folderReview)
    {
        var reach = RuleId == "IDE0055"
            ? "The fix formats the whitespace of this whole file"
            : $"The fix covers every {RuleId} in this file";
        return reach + (folderReview ? "." : ", also lines this push did not change.");
    }
}
