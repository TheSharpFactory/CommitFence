using CF.Core.Setup;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Inputs needed to report a failed SDK doctor check tied to a repository's global.json file.
/// </summary>
internal sealed class GlobalJsonFailure
{
    public DoctorText Found { get; init; }

    public DoctorText Fix { get; init; }

    public string Path { get; init; }

    public string Text { get; init; }

    public int? Line { get; init; }

    public string Version { get; init; }

    public int? RelatedLine { get; init; }
}