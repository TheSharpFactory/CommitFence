namespace CF.Core.Services;

/// <summary>Reads a repository's local push review history and its current rule descriptions.</summary>
public interface IStatsService
{
    /// <summary>The last 30 local days, or null outside a repository.</summary>
    /// <param name="folder">A folder used to locate the repository.</param>
    /// <returns>The report for the past 30 local days, or null outside a repository.</returns>
    StatsReport Read(string folder);
}