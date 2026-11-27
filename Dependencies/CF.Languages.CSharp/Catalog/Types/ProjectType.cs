using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The project artifact type: the syntax and MSBuild-evaluated facts of a project file.
/// </summary>
internal static class ProjectType
{
    /// <summary>The name of the project artifact.</summary>
    public const string Name = "project";

    /// <summary>The Sdk attribute of the Project element.</summary>
    public const string Sdk = "sdk";

    /// <summary>The evaluated TargetFramework, or TargetFrameworks joined as written.</summary>
    public const string TargetFramework = "targetFramework";

    /// <summary>The evaluated Nullable property.</summary>
    public const string Nullable = "nullable";

    /// <summary>The evaluated ImplicitUsings property.</summary>
    public const string ImplicitUsings = "implicitUsings";

    /// <summary>The evaluated GenerateDocumentationFile property.</summary>
    public const string GenerateDocumentationFile = "generateDocumentationFile";

    /// <summary>The evaluated EnforceCodeStyleInBuild property.</summary>
    public const string EnforceCodeStyleInBuild = "enforceCodeStyleInBuild";

    /// <summary>The evaluated RootNamespace property.</summary>
    public const string RootNamespace = "rootNamespace";

    /// <summary>The evaluated SatelliteResourceLanguages property.</summary>
    public const string SatelliteResourceLanguages = "satelliteResourceLanguages";

    /// <summary>The evaluated ResourceLanguages property.</summary>
    public const string ResourceLanguages = "resourceLanguages";

    /// <summary>The evaluated OutputType property.</summary>
    public const string OutputType = "outputType";

    /// <summary>The evaluated IsTestProject property.</summary>
    public const string IsTestProject = "isTestProject";

    /// <summary>The evaluated RestorePackagesWithLockFile property.</summary>
    public const string RestorePackagesWithLockFile = "restorePackagesWithLockFile";

    /// <summary>The sorted PackageReference names, separated by a comma and a space.</summary>
    public const string Packages = "packages";

    /// <summary>Whether any PackageReference version is an exact [x] range.</summary>
    public const string PinnedVersions = "pinnedVersions";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType? Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            new PropertyDescriptor(CSharpNames.Name, PropertyKind.Syntax, PropertyValueType.Text, "The file name, including its .csproj extension and without its directory.", NoValues) { RuleVersion = CoverageRuleVersion, ReadsFileName = true },
            CoverageSyntax(Sdk, PropertyValueType.Text, "The Sdk attribute of the Project element, or empty when none is written.", NoValues),
            CoverageMeaning(TargetFramework, PropertyValueType.Text, "The evaluated TargetFramework, or TargetFrameworks joined as written when the project targets more than one, or empty when not set.", NoValues),
            CoverageMeaning(Nullable, PropertyValueType.Text, "The evaluated Nullable property, or empty when not set.", NoValues),
            CoverageMeaning(ImplicitUsings, PropertyValueType.Text, "The evaluated ImplicitUsings property, or empty when not set.", NoValues),
            CoverageMeaning(GenerateDocumentationFile, PropertyValueType.Text, "The evaluated GenerateDocumentationFile property, or empty when not set.", NoValues),
            CoverageMeaning(EnforceCodeStyleInBuild, PropertyValueType.Text, "The evaluated EnforceCodeStyleInBuild property, or empty when not set.", NoValues),
            CoverageMeaning(RootNamespace, PropertyValueType.Text, "The evaluated RootNamespace property, or empty when not set.", NoValues),
            CoverageMeaning(SatelliteResourceLanguages, PropertyValueType.Text, "The evaluated SatelliteResourceLanguages property, or empty when not set.", NoValues),
            CoverageMeaning(ResourceLanguages, PropertyValueType.Text, "The evaluated ResourceLanguages property, or empty when not set.", NoValues),
            CoverageMeaning(OutputType, PropertyValueType.Text, "The evaluated OutputType property, or empty when not set.", NoValues),
            CoverageMeaning(IsTestProject, PropertyValueType.Text, "The evaluated IsTestProject property, or empty when not set.", NoValues),
            CoverageMeaning(RestorePackagesWithLockFile, PropertyValueType.Text, "The evaluated RestorePackagesWithLockFile property, or empty when not set.", NoValues),
            CoverageMeaning(Packages, PropertyValueType.Text, "The PackageReference names, sorted and separated by a comma and a space, or empty when none.", NoValues),
            CoverageMeaning(PinnedVersions, PropertyValueType.Boolean, "Whether any PackageReference version is an exact [x] range.", NoValues)
        };

        return new ArtifactType(Name, "A project file (.csproj).", properties) { RuleVersion = CoverageRuleVersion };
    }
}