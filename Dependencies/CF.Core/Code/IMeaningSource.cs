using System.Collections.Generic;

namespace CF.Core.Code;

/// <summary>
/// Where a language's meaning comes from: what the compiler knows and syntax does not.
/// </summary>
/// <remarks>
/// It turns the answers into the meaning properties of the artifacts the reader found, and answers for a piece of code
/// with no build, for trying a rule.
/// </remarks>
public interface IMeaningSource
{
    /// <summary>
    /// The artifacts of the file with their meaning properties, and the artifacts that only meaning knows, such as
    /// usages.
    /// </summary>
    /// <remarks>
    /// An artifact the answers say nothing about, because no part of the build compiled it, is left out: it cannot be
    /// judged.
    /// </remarks>
    /// <param name="file">The source file being evaluated.</param>
    /// <param name="artifacts">The syntax artifacts parsed from <paramref name="file"/>.</param>
    /// <param name="answers">The compiler semantic answers collected for the tree.</param>
    /// <returns>The enriched syntax artifacts that were compiled together with semantic-only artifacts.</returns>
    IReadOnlyList<Artifact> Apply(CodeFile file, IReadOnlyList<Artifact> artifacts, MeaningAnswers answers);

    /// <summary>
    /// Why the build answers do not cover this file for rules that need meaning, or nothing when they do.
    /// </summary>
    /// <param name="file">The source file to check coverage for.</param>
    /// <param name="answers">The semantic answers collected from the build.</param>
    /// <returns>A plain explanation of why semantic coverage is missing, or <c>null</c> when covered.</returns>
    string FindMissingCoverage(CodeFile file, MeaningAnswers answers)
    {
        return null;
    }

    /// <summary>
    /// What the changed files mean, read with no build, for a review that makes none.
    /// </summary>
    /// <remarks>
    /// Each file is read on its own: a name it uses that is declared in another file, or comes from a package, gives no
    /// answer, so a rule does not match there. Nothing is built, no copy is made and nothing is written.
    /// </remarks>
    /// <param name="files">The changed source files of the language, with their text.</param>
    /// <returns>The answers and the kinds of artifact they cannot judge, or <c>null</c> when the language cannot answer without a build.</returns>
    MeaningWithoutBuild CollectWithoutBuild(IReadOnlyList<CodeFile> files)
    {
        return null;
    }
}