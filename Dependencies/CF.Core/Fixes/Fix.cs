using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Texts;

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

    /// <summary>The complete unified diff: three lines of context around each change, the lines shown without their endings.</summary>
    public string Patch { get; init; }

    /// <summary>How many places of the rule in this file the fix changes; nothing is known when it is 0.</summary>
    public int PlacesFixed { get; init; }

    /// <summary>The places of the rule in this file that the fix leaves as they were, each with its reason.</summary>
    public IReadOnlyList<PlaceNotFixed> NotFixed { get; init; } = Array.Empty<PlaceNotFixed>();

    /// <summary>One sentence for each place whose fix changes what the program does, or leaves words for the person to write.</summary>
    public IReadOnlyList<string> Changes { get; init; } = Array.Empty<string>();

    /// <summary>The line ending or encoding changes that the text patch cannot show.</summary>
    public string ByteChanges { get; init; } = string.Empty;

    /// <summary>Whether the fix changes the place of a finding: false for a finding at a place the fix left as it was.</summary>
    /// <param name="finding">The finding of the rule this fix is for.</param>
    /// <returns>True when the place of the finding is not one of the places left as they were.</returns>
    public bool Covers(Finding finding)
    {
        return PlaceLeftAlone(finding) == null;
    }

    /// <summary>Explains why a finding was left as it was.</summary>
    /// <param name="finding">The finding of the rule this fix is for.</param>
    /// <returns>The sentence to show, or null when the fix covers the finding.</returns>
    public string NoFixTextFor(Finding finding)
    {
        var place = PlaceLeftAlone(finding);

        return place == null ? null : FixSentences.Because(place.Reason);
    }

    private PlaceNotFixed PlaceLeftAlone(Finding finding)
    {
        if(!finding.Line.HasValue)
            return null;

        foreach(var place in NotFixed)
        {
            if(place.Line == finding.Line.Value && (!finding.Column.HasValue || place.Column == finding.Column.Value))
                return place;
        }

        return null;
    }

    /// <summary>Explains the size and reach of the fix in a push or folder review.</summary>
    /// <param name="folderReview">Whether the review is of a whole folder, not of a push.</param>
    /// <returns>A sentence that says how many places of the rule in this file the fix changes, and whether it reaches lines the push did not change.</returns>
    public string DescribeReach(bool folderReview)
    {
        var count = CountPatch();
        var places = PlacesFixed > 0 ? PlacesFixed : count.Places;
        var lines = string.Create(CultureInfo.InvariantCulture, $"(+{count.Added} −{count.Removed})");
        var reach = NotFixed.Count == 0
            ? string.Create(CultureInfo.InvariantCulture, $"The fix changes {places} {(places == 1 ? "place" : "places")} {lines}, every {RuleId} in this file")
            : string.Create(CultureInfo.InvariantCulture, $"The fix changes {places} of {places + NotFixed.Count} places of {RuleId} in this file {lines}");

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
            var line = TextPieces.TakeNext(ref remaining, '\n');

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