using System;
using CF.Core.Ports;

namespace CF.Core.Services;

/// <summary>A recorded review with its end time in the local calendar.</summary>
internal sealed class StatsLocalReview
{
    public StatsLocalReview(ReviewRecord record, DateTimeOffset endedAt)
    {
        Record = record;
        EndedAt = endedAt;
    }

    public ReviewRecord Record { get; }

    public DateTimeOffset EndedAt { get; }

    public DateOnly Date
    {
        get { return DateOnly.FromDateTime(EndedAt.Date); }
    }
}