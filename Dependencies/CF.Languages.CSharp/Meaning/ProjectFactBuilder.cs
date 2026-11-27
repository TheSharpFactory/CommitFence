namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// Collects evaluated MSBuild properties and PackageReference items across the target frameworks of one project.
/// </summary>
internal sealed class ProjectFactBuilder
{
    private readonly string _file;
    private readonly string _targetFramework;
    private readonly HashSet<string> _packages = new HashSet<string>(StringComparer.Ordinal);
    private bool _hasProperties;
    private string _nullable = string.Empty;
    private string _implicitUsings = string.Empty;
    private string _generateDocumentationFile = string.Empty;
    private string _enforceCodeStyleInBuild = string.Empty;
    private string _rootNamespace = string.Empty;
    private string _satelliteResourceLanguages = string.Empty;
    private string _resourceLanguages = string.Empty;
    private string _outputType = string.Empty;
    private string _isTestProject = string.Empty;
    private string _restorePackagesWithLockFile = string.Empty;
    private bool _pinnedVersions;

    /// <summary>Creates a builder for one project file and its target framework text.</summary>
    public ProjectFactBuilder(string file, string targetFramework)
    {
        _file = file;
        _targetFramework = targetFramework;
    }

    /// <summary>Records the MSBuild properties from an evaluated target framework unit.</summary>
    public void AddUnitProperties(Dictionary<string, string> properties)
    {
        if(_hasProperties)
            return;

        _hasProperties = true;
        _nullable = Read(properties, "Nullable");
        _implicitUsings = Read(properties, "ImplicitUsings");
        _generateDocumentationFile = Read(properties, "GenerateDocumentationFile");
        _enforceCodeStyleInBuild = Read(properties, "EnforceCodeStyleInBuild");
        _rootNamespace = Read(properties, "RootNamespace");
        _satelliteResourceLanguages = Read(properties, "SatelliteResourceLanguages");
        _resourceLanguages = Read(properties, "ResourceLanguages");
        _outputType = Read(properties, "OutputType");
        _isTestProject = Read(properties, "IsTestProject");
        _restorePackagesWithLockFile = Read(properties, "RestorePackagesWithLockFile");
    }

    /// <summary>Records one PackageReference item and whether its version is pinned to an exact range.</summary>
    public void AddPackage(string name, string? version, string? versionOverride)
    {
        var trimmed = name.Trim();
        if(trimmed.Length > 0)
            _packages.Add(trimmed);

        if(IsExactPin(version) || IsExactPin(versionOverride))
            _pinnedVersions = true;
    }

    /// <summary>Builds the immutable evaluated project fact.</summary>
    public ProjectFact Build()
    {
        var sorted = new List<string>(_packages);
        sorted.Sort(StringComparer.Ordinal);

        return new ProjectFact
        {
            File = _file,
            TargetFramework = _targetFramework,
            Nullable = _nullable,
            ImplicitUsings = _implicitUsings,
            GenerateDocumentationFile = _generateDocumentationFile,
            EnforceCodeStyleInBuild = _enforceCodeStyleInBuild,
            RootNamespace = _rootNamespace,
            SatelliteResourceLanguages = _satelliteResourceLanguages,
            ResourceLanguages = _resourceLanguages,
            OutputType = _outputType,
            IsTestProject = _isTestProject,
            RestorePackagesWithLockFile = _restorePackagesWithLockFile,
            Packages = string.Join(", ", sorted),
            PinnedVersions = _pinnedVersions
        };
    }

    private static string Read(Dictionary<string, string> properties, string name)
    {
        if(!properties.TryGetValue(name, out var value) || value == null)
            return string.Empty;

        return value.Trim();
    }

    private static bool IsExactPin(string? version)
    {
        if(string.IsNullOrWhiteSpace(version))
            return false;

        var trimmed = version.AsSpan().Trim();
        if(trimmed.Length <= 2 || trimmed[0] != '[' || trimmed[trimmed.Length - 1] != ']')
            return false;

        var inner = trimmed.Slice(1, trimmed.Length - 2).Trim();
        return !inner.IsEmpty && inner.IndexOf(',') < 0;
    }
}