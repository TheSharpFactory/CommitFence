namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The MSBuild-evaluated properties and package facts of one project file.
/// </summary>
internal sealed class ProjectFact
{
    /// <summary>The project file path relative to the tree, with forward slashes.</summary>
    public required string File { get; init; }

    /// <summary>The evaluated TargetFramework, or TargetFrameworks joined as written.</summary>
    public string TargetFramework { get; init; } = string.Empty;

    /// <summary>The evaluated Nullable property.</summary>
    public string Nullable { get; init; } = string.Empty;

    /// <summary>The evaluated ImplicitUsings property.</summary>
    public string ImplicitUsings { get; init; } = string.Empty;

    /// <summary>The evaluated GenerateDocumentationFile property.</summary>
    public string GenerateDocumentationFile { get; init; } = string.Empty;

    /// <summary>The evaluated EnforceCodeStyleInBuild property.</summary>
    public string EnforceCodeStyleInBuild { get; init; } = string.Empty;

    /// <summary>The evaluated RootNamespace property.</summary>
    public string RootNamespace { get; init; } = string.Empty;

    /// <summary>The evaluated SatelliteResourceLanguages property.</summary>
    public string SatelliteResourceLanguages { get; init; } = string.Empty;

    /// <summary>The evaluated ResourceLanguages property.</summary>
    public string ResourceLanguages { get; init; } = string.Empty;

    /// <summary>The evaluated OutputType property.</summary>
    public string OutputType { get; init; } = string.Empty;

    /// <summary>The evaluated IsTestProject property.</summary>
    public string IsTestProject { get; init; } = string.Empty;

    /// <summary>The evaluated RestorePackagesWithLockFile property.</summary>
    public string RestorePackagesWithLockFile { get; init; } = string.Empty;

    /// <summary>The sorted PackageReference names, separated by a comma and a space.</summary>
    public string Packages { get; init; } = string.Empty;

    /// <summary>Whether any PackageReference version is an exact [x] range.</summary>
    public bool PinnedVersions { get; init; }

    /// <summary>Whether any target framework evaluates UseWPF to true.</summary>
    public bool UseWPF { get; init; }

    /// <summary>Whether any target framework evaluates UseWindowsForms to true.</summary>
    public bool UseWindowsForms { get; init; }

    /// <summary>Whether any target framework evaluates UseMaui to true.</summary>
    public bool UseMaui { get; init; }
}