using System;
using System.Globalization;

namespace CF.Core.Services;

/// <summary>A review's time and size, in the local calendar.</summary>
public sealed record StatsReviewTime
{
    /// <summary>Creates a stats review time.</summary>
    /// <param name="endedAt">The local time when the review finished.</param>
    /// <param name="milliseconds">The review duration in milliseconds.</param>
    /// <param name="filesReviewed">The number of files the review covered.</param>
    public StatsReviewTime(DateTimeOffset endedAt, long milliseconds, int filesReviewed)
    {
        EndedAt = endedAt;
        Milliseconds = milliseconds;
        FilesReviewed = filesReviewed;
    }

    /// <summary>The local time when the review finished.</summary>
    public DateTimeOffset EndedAt { get; init; }

    /// <summary>The review duration in milliseconds.</summary>
    public long Milliseconds { get; init; }

    /// <summary>The number of files the review covered.</summary>
    public int FilesReviewed { get; init; }

    /// <summary>The slowest review's date, time and file count.</summary>
    /// <returns>The local date and time followed by the reviewed file count.</returns>
    public string Details()
    {
        return $"{EndedAt.ToString("ddd d MMM, HH:mm", CultureInfo.InvariantCulture)}, {FilesReviewed} {(FilesReviewed == 1 ? "file" : "files")}";
    }
}