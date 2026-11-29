using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog.Types;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The meaning properties of a project file: its settings as the build evaluated them.
/// </summary>
internal sealed partial class MeaningApplier
{
    private List<Property> FindProjectProperties(CodeFile file)
    {
        var project = _index.FindProject(file.Path);

        if(project == null)
            return null;

        return new List<Property>
        {
            Text(ProjectType.TargetFramework, project.TargetFramework),
            Text(ProjectType.Nullable, project.Nullable),
            Text(ProjectType.ImplicitUsings, project.ImplicitUsings),
            Text(ProjectType.GenerateDocumentationFile, project.GenerateDocumentationFile),
            Text(ProjectType.EnforceCodeStyleInBuild, project.EnforceCodeStyleInBuild),
            Text(ProjectType.RootNamespace, project.RootNamespace),
            Text(ProjectType.SatelliteResourceLanguages, project.SatelliteResourceLanguages),
            Text(ProjectType.ResourceLanguages, project.ResourceLanguages),
            Text(ProjectType.OutputType, project.OutputType),
            Text(ProjectType.IsTestProject, project.IsTestProject),
            Text(ProjectType.RestorePackagesWithLockFile, project.RestorePackagesWithLockFile),
            Text(ProjectType.Packages, project.Packages),
            Flag(ProjectType.PinnedVersions, project.PinnedVersions),
            Flag(ProjectType.UseWPF, project.UseWPF),
            Flag(ProjectType.UseWindowsForms, project.UseWindowsForms),
            Flag(ProjectType.UseMaui, project.UseMaui)
        };
    }
}