namespace CF.Core.Ports;

/// <summary>The readable records and the number of lines left out.</summary>
public sealed record ReviewHistoryRead(IReadOnlyList<ReviewRecord> Records, int UnreadableLines);
