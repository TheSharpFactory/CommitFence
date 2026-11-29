using System.Collections.Generic;
using CF.Core.Findings;

namespace CF.Core.Services;

/// <summary>A file severity and its push effect in each column. A null effect means off.</summary>
public sealed record StrictnessRow(string Word, IReadOnlyList<Severity?> Effects);