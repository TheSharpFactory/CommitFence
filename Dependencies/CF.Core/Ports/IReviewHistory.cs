namespace CF.Core.Ports;

/// <summary>The local history of reviews that judged pushes from a repository.</summary>
public interface IReviewHistory
{
    /// <summary>Reads the history, leaving out and counting damaged or unsupported lines.</summary>
    /// <param name="repository">The repository whose review history should be read.</param>
    /// <returns>The parsed records, count of unreadable lines, and any read error.</returns>
    ReviewHistoryRead Read(RepositoryLocation repository);

    /// <summary>Appends while the caller holds the repository's review lock.</summary>
    /// <param name="repository">The repository whose review history is updated.</param>
    /// <param name="record">The completed review record to append.</param>
    void Append(RepositoryLocation repository, ReviewRecord record);
}