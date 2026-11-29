using System;
using System.Collections.Generic;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// Collects evaluated MSBuild properties and PackageReference items across the target frameworks of one project.
/// </summary>
internal sealed class ProjectFactBuilder
{
    private readonly string _file;
    private readonly string _targetFramework;
    private readonly HashSet<string> _packages = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<string> _nullable = new List<string>();
    private readonly List<string> _implicitUsings = new List<string>();
    private readonly List<string> _generateDocumentationFile = new List<string>();
    private readonly List<string> _enforceCodeStyleInBuild = new List<string>();
    private readonly List<string> _rootNamespace = new List<string>();
    private readonly List<string> _satelliteResourceLanguages = new List<string>();
    private readonly List<string> _resourceLanguages = new List<string>();
    private readonly List<string> _outputType = new List<string>();
    private readonly List<string> _isTestProject = new List<string>();
    private readonly List<string> _restorePackagesWithLockFile = new List<string>();
    private bool _pinnedVersions;
    private bool _useWpf;
    private bool _useWindowsForms;
    private bool _useMaui;

    /// <summary>Creates a builder for one project file and its target framework text.</summary>
    public ProjectFactBuilder(string file, string targetFramework)
    {
        _file = file;
        _targetFramework = targetFramework;
    }

    /// <summary>Records the MSBuild properties from an evaluated target framework unit in TargetFrameworks order.</summary>
    public void AddUnitProperties(Dictionary<string, string> properties)
    {
        _nullable.Add(Read(properties, "Nullable"));
        _implicitUsings.Add(Read(properties, "ImplicitUsings"));
        _generateDocumentationFile.Add(Read(properties, "GenerateDocumentationFile"));
        _enforceCodeStyleInBuild.Add(Read(properties, "EnforceCodeStyleInBuild"));
        _rootNamespace.Add(Read(properties, "RootNamespace"));
        _satelliteResourceLanguages.Add(Read(properties, "SatelliteResourceLanguages"));
        _resourceLanguages.Add(Read(properties, "ResourceLanguages"));
        _outputType.Add(Read(properties, "OutputType"));
        _isTestProject.Add(Read(properties, "IsTestProject"));
        _restorePackagesWithLockFile.Add(Read(properties, "RestorePackagesWithLockFile"));

        if(IsTrue(Read(properties, "UseWPF")))
            _useWpf = true;

        if(IsTrue(Read(properties, "UseWindowsForms")))
            _useWindowsForms = true;

        if(IsTrue(Read(properties, "UseMaui")))
            _useMaui = true;
    }

    /// <summary>Records one PackageReference item and whether its version or central PackageVersion is pinned to an exact range.</summary>
    public void AddPackage(string name, string version, string versionOverride, bool centrallyPinned = false)
    {
        var trimmed = name.Trim();

        if(trimmed.Length > 0)
            _packages.Add(trimmed);

        if(IsExactPin(version) || IsExactPin(versionOverride) || (centrallyPinned && string.IsNullOrWhiteSpace(versionOverride)))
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
            Nullable = CombineValues(_nullable),
            ImplicitUsings = CombineValues(_implicitUsings),
            GenerateDocumentationFile = CombineValues(_generateDocumentationFile),
            EnforceCodeStyleInBuild = CombineValues(_enforceCodeStyleInBuild),
            RootNamespace = CombineValues(_rootNamespace),
            SatelliteResourceLanguages = CombineValues(_satelliteResourceLanguages),
            ResourceLanguages = CombineValues(_resourceLanguages),
            OutputType = CombineValues(_outputType),
            IsTestProject = CombineValues(_isTestProject),
            RestorePackagesWithLockFile = CombineValues(_restorePackagesWithLockFile),
            Packages = string.Join(", ", sorted),
            PinnedVersions = _pinnedVersions,
            UseWPF = _useWpf,
            UseWindowsForms = _useWindowsForms,
            UseMaui = _useMaui
        };
    }

    private static string CombineValues(List<string> values)
    {
        if(values.Count == 0)
            return string.Empty;

        var first = values[0];

        for(var i = 1; i < values.Count; i++)
        {
            if(string.CompareOrdinal(values[i], first) != 0)
                return string.Join(";", values);
        }

        return first;
    }

    private static string Read(Dictionary<string, string> properties, string name)
    {
        if(!properties.TryGetValue(name, out var value) || value == null)
            return string.Empty;

        return value.Trim();
    }

    /// <summary>Whether an MSBuild version range is an exact pin such as [1.2.3].</summary>
    public static bool IsExactPin(string version)
    {
        if(string.IsNullOrWhiteSpace(version))
            return false;

        var trimmed = version.AsSpan().Trim();

        if(trimmed.Length <= 2 || trimmed[0] != '[' || trimmed[trimmed.Length - 1] != ']')
            return false;

        var inner = trimmed.Slice(1, trimmed.Length - 2).Trim();

        return !inner.IsEmpty && inner.IndexOf(',') < 0;
    }

    private static bool IsTrue(string value)
    {
        return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }
}