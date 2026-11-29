using System;
using System.Globalization;
using CF.Core.Ports;

namespace CF.Core.Fixes;

/// <summary>A file-wide fix with its exact input, output and displayed patch.</summary>
public sealed class Fix
{
    /// <summary>Creates a preview of a fix of a single file. The fix keeps copies of the bytes it is given.</summary>
    /// <param name="before">The reviewed bytes.</param>
    /// <param name="after">The complete fixed file.</param>
    public Fix(byte[] before, byte[] after)
    {
        Before = before.AsSpan().ToArray();
        After = after.AsSpan().ToArray();
    }

    /// <summary>The repository the preview belongs to.</summary>
    public RepositoryLocation Repository { get; init; }

    /// <summary>The path of the file relative to the repository.</summary>
    public string File { get; init; }

    /// <summary>The rule this preview fixes.</summary>
    public string RuleId { get; init; }

    /// <summary>The reviewed bytes.</summary>
    public ReadOnlyMemory<byte> Before { get; }

    /// <summary>The complete fixed file.</summary>
    public ReadOnlyMemory<byte> After { get; }

    /// <summary>The complete unified diff as git printed it.</summary>
    public string Patch { get; init; }

    /// <summary>The line ending or encoding changes that the text patch cannot show.</summary>
    public string ByteChanges { get; init; } = string.Empty;

    /// <summary>Explains the size and reach of the fix in a push or folder review.</summary>
    /// <param name="folderReview">Whether the review is of a whole folder, not of a push.</param>
    /// <returns>A sentence that says how many places the fix changes and whether it reaches lines the push did not change.</returns>
    public string DescribeReach(bool folderReview)
    {
        var count = CountPatch();
        var places = count.Places;
        var size = string.Create(CultureInfo.InvariantCulture, $"{places} {(places == 1 ? "place" : "places")} (+{count.Added} −{count.Removed})");
        var reach = RuleId == "IDE0055"
            ? $"The fix formats the whitespace of this whole file: {size}"
            : $"The fix changes {size}, every {RuleId} in this file";

        return reach + (folderReview ? "." : ", also lines this push did not change.");
    }

    // a place is a run of changed lines: git joins changes a few lines apart into one hunk, but a reader sees two
    private PatchCount CountPatch()
    {
        var places = 0;
        var added = 0;
        var removed = 0;
        var inHunk = false;
        var inRun = false;
        var remaining = Patch.AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

            if(line.StartsWith('\\'))
                continue;

            if(line.StartsWith("@@ ", StringComparison.Ordinal))
            {
                inHunk = true;
                inRun = false;
                continue;
            }

            var isChange = inHunk && (line.StartsWith('+') || line.StartsWith('-'));

            if(isChange && !inRun)
                places++;

            if(isChange && line.StartsWith('+'))
            {
                added++;
            }
            else if(isChange)
            {
                removed++;
            }

            inRun = isChange;
        }

        return new PatchCount(places, added, removed);
    }
}