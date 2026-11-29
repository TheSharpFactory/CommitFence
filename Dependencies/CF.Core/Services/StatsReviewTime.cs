using System;
using System.Globalization;

namespace CF.Core.Services;

/// <summary>A review's time and size, in the local calendar.</summary>
public sealed record StatsReviewTime(DateTimeOffset EndedAt, long Milliseconds, int FilesReviewed)
{
    /// <summary>The slowest review's date, time and file count.</summary>
    public string Details()
    {
        return $"{EndedAt.ToString("ddd d MMM, HH:mm", CultureInfo.InvariantCulture)}, {FilesReviewed} {(FilesReviewed == 1 ? "file" : "files")}";
    }
}