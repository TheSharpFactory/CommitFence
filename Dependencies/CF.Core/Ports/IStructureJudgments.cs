namespace CF.Core.Ports;

/// <summary>The last review that finished judging layer directions in each repository.</summary>
public interface IStructureJudgments
{
    /// <summary>Reads the last judgment, if it can be read.</summary>
    /// <param name="repository">The repository whose last structure judgment is requested.</param>
    /// <returns>The stored judgment, or <c>null</c> when none exists or it cannot be read.</returns>
    StructureJudgment Read(RepositoryLocation repository);

    /// <summary>Replaces the last judgment if it can be saved. Storage failures do not fail a review.</summary>
    /// <param name="repository">The repository the judgment belongs to.</param>
    /// <param name="judgment">The completed structure judgment to store.</param>
    void Save(RepositoryLocation repository, StructureJudgment judgment);
}