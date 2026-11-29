using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// In-memory review history store with optional read and write failure simulation.
/// </summary>
internal sealed class MemoryHistory : IReviewHistory
{
    public bool Fail { get; init; }

    public string ReadError { get; init; }

    public List<ReviewRecord> Records { get; } = new List<ReviewRecord>();

    public int Unreadable { get; set; }

    public int Appends { get; private set; }

    public ReviewHistoryRead Read(RepositoryLocation repository)
    {
        return new ReviewHistoryRead(Records, Unreadable, ReadError);
    }

    public void Append(RepositoryLocation repository, ReviewRecord record)
    {
        Appends++;
        if(Fail)
            throw new IOException("History is not writable.");

        Records.Add(record);
    }
}