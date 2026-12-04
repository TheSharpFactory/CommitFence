namespace CF.Analysis.Build;

/// <summary>
/// What a file is to the build of a project, which decides when it is read.
/// </summary>
internal enum BuildFileRole
{
    /// <summary>Not a file the reading of usings takes.</summary>
    None,

    /// <summary>The nearest Directory.Build.props: read before the SDK and the project.</summary>
    Props,

    /// <summary>A project file.</summary>
    Project,

    /// <summary>The nearest Directory.Build.targets: read after the project.</summary>
    Targets
}