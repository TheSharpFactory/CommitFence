using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Core.Code;
using static CF.Analysis.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The project artifact type: the syntax and MSBuild-evaluated facts of a project file.
/// </summary>
internal static class ProjectType
{
    /// <summary>The name of the project artifact.</summary>
    public static string Name { get; } = "project";

    /// <summary>The Sdk attribute of the Project element.</summary>
    public static string Sdk { get; } = "sdk";

    /// <summary>The evaluated TargetFramework, or TargetFrameworks joined as written.</summary>
    public static string TargetFramework { get; } = "targetFramework";

    /// <summary>The evaluated Nullable property.</summary>
    public static string Nullable { get; } = "nullable";

    /// <summary>The evaluated ImplicitUsings property.</summary>
    public static string ImplicitUsings { get; } = "implicitUsings";

    /// <summary>The evaluated GenerateDocumentationFile property.</summary>
    public static string GenerateDocumentationFile { get; } = "generateDocumentationFile";

    /// <summary>The evaluated EnforceCodeStyleInBuild property.</summary>
    public static string EnforceCodeStyleInBuild { get; } = "enforceCodeStyleInBuild";

    /// <summary>The evaluated RootNamespace property.</summary>
    public static string RootNamespace { get; } = "rootNamespace";

    /// <summary>The evaluated SatelliteResourceLanguages property.</summary>
    public static string SatelliteResourceLanguages { get; } = "satelliteResourceLanguages";

    /// <summary>The evaluated ResourceLanguages property.</summary>
    public static string ResourceLanguages { get; } = "resourceLanguages";

    /// <summary>The evaluated OutputType property.</summary>
    public static string OutputType { get; } = "outputType";

    /// <summary>The evaluated IsTestProject property.</summary>
    public static string IsTestProject { get; } = "isTestProject";

    /// <summary>The evaluated RestorePackagesWithLockFile property.</summary>
    public static string RestorePackagesWithLockFile { get; } = "restorePackagesWithLockFile";

    /// <summary>The sorted PackageReference names, separated by a comma and a space.</summary>
    public static string Packages { get; } = "packages";

    /// <summary>Whether any PackageReference or referenced PackageVersion is an exact [x] range.</summary>
    public static string PinnedVersions { get; } = "pinnedVersions";

    /// <summary>Whether any target framework evaluates UseWPF to true.</summary>
    public static string UseWPF { get; } = "useWPF";

    /// <summary>Whether any target framework evaluates UseWindowsForms to true.</summary>
    public static string UseWindowsForms { get; } = "useWindowsForms";

    /// <summary>Whether any target framework evaluates UseMaui to true.</summary>
    public static string UseMaui { get; } = "useMaui";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            new PropertyDescriptor
            {
                Name = CSharpNames.Name,
                Kind = PropertyKind.Syntax,
                ValueType = PropertyValueType.Text,
                Description = "The file name, including its .csproj extension and without its directory.",
                AllowedValues = NoValues,
                RuleVersion = CoverageRuleVersion,
                ReadsFileName = true
            },
            CoverageSyntax(Sdk, PropertyValueType.Text, "The Sdk attribute of the Project element, or empty when none is written.", NoValues),
            CoverageMeaning(TargetFramework, PropertyValueType.Text, "The evaluated TargetFramework, or TargetFrameworks joined as written when the project targets more than one, or empty when not set.", NoValues),
            EvaluatedProperty(Nullable, "Nullable"),
            EvaluatedProperty(ImplicitUsings, "ImplicitUsings"),
            EvaluatedProperty(GenerateDocumentationFile, "GenerateDocumentationFile"),
            EvaluatedProperty(EnforceCodeStyleInBuild, "EnforceCodeStyleInBuild"),
            EvaluatedProperty(RootNamespace, "RootNamespace"),
            EvaluatedProperty(SatelliteResourceLanguages, "SatelliteResourceLanguages"),
            EvaluatedProperty(ResourceLanguages, "ResourceLanguages"),
            EvaluatedProperty(OutputType, "OutputType"),
            EvaluatedProperty(IsTestProject, "IsTestProject"),
            EvaluatedProperty(RestorePackagesWithLockFile, "RestorePackagesWithLockFile"),
            CoverageMeaning(Packages, PropertyValueType.Text, "The PackageReference names, sorted and separated by a comma and a space, or empty when none.", NoValues),
            CoverageMeaning(PinnedVersions, PropertyValueType.Boolean, "Whether any PackageReference or referenced PackageVersion is an exact [x] range.", NoValues),
            CoverageMeaning(UseWPF, PropertyValueType.Boolean, "Whether any target framework evaluates UseWPF to true.", NoValues),
            CoverageMeaning(UseWindowsForms, PropertyValueType.Boolean, "Whether any target framework evaluates UseWindowsForms to true.", NoValues),
            CoverageMeaning(UseMaui, PropertyValueType.Boolean, "Whether any target framework evaluates UseMaui to true.", NoValues)
        };

        return new ArtifactType(Name, "A project file (.csproj).", properties) { RuleVersion = CoverageRuleVersion };
    }

    private static PropertyDescriptor EvaluatedProperty(string name, string msBuildName)
    {
        var description = $"The evaluated {msBuildName} property, or empty when not set; when target frameworks differ, their values are joined by ; in the order of TargetFrameworks.";

        return CoverageMeaning(name, PropertyValueType.Text, description, NoValues);
    }
}