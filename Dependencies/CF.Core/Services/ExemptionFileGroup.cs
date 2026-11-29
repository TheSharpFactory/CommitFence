using System.Collections.Generic;

namespace CF.Core.Services;

/// <summary>The exemptions of one file.</summary>
/// <param name="Path">The path of the file in the repository.</param>
/// <param name="Exemptions">Its exemptions, by line.</param>
public sealed record ExemptionFileGroup(string Path, IReadOnlyList<ExemptionEntry> Exemptions);