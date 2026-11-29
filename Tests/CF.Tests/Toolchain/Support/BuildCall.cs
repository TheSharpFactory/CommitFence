using System.Collections.Generic;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// One request to compile a unit, as the review made it.
/// </summary>
internal sealed record BuildCall(string Project, string Framework, string LogPath, IReadOnlyList<string> LetThrough);