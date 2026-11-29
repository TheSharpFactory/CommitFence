using System.Collections.Generic;

namespace CF.Core.Ports;

/// <summary>The readable records, the number of lines left out and any error that stopped the read.</summary>
public sealed record ReviewHistoryRead
{
    /// <summary>
    /// Creates a review history read result.
    /// </summary>
    /// <param name="records">The review records parsed before completion or failure.</param>
    /// <param name="unreadableLines">The count of damaged or unsupported lines skipped during reading.</param>
    /// <param name="readError">The error message if reading stopped early, or <c>null</c> when reading succeeded.</param>
    public ReviewHistoryRead(IReadOnlyList<ReviewRecord> records, int unreadableLines, string readError = null)
    {
        Records = records;
        UnreadableLines = unreadableLines;
        ReadError = readError;
    }

    /// <summary>The review records read from history.</summary>
    public IReadOnlyList<ReviewRecord> Records { get; init; }

    /// <summary>The number of damaged or unsupported lines skipped while reading.</summary>
    public int UnreadableLines { get; init; }

    /// <summary>The error message if reading stopped early, or <c>null</c> when complete.</summary>
    public string ReadError { get; init; }
}