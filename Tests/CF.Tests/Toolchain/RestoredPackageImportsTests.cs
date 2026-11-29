using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Languages.CSharp.Toolchain;
using Xunit;

namespace CF.Tests.Toolchain;

/// <summary>
/// Which projects a restore changed: the two files it writes for a project are read before it and compared after it.
/// </summary>
public sealed class RestoredPackageImportsTests
{
    /// <summary>
    /// A project is told when only the second of its two files changed, and a project whose files stayed is not.
    /// </summary>
    [Fact]
    public void ProjectWithOnlyItsTargetsFileRewrittenIsToldAndAnUntouchedOneIsNot()
    {
        using(var folder = new TestFolder())
        {
            var changed = UnitIn(folder.Path, "Changed");
            var same = UnitIn(folder.Path, "Same");

            foreach(var file in changed.PackageImportFiles)
            {
                File.WriteAllText(file, "<Project />");
            }

            foreach(var file in same.PackageImportFiles)
            {
                File.WriteAllText(file, "<Project />");
            }

            var plan = new BuildPlan(new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal), new ProjectUnit[] { changed, same }, new List<string>());
            var imports = new RestoredPackageImports(new SystemFileSystem(), plan);

            Assert.Empty(imports.FindChanged());

            File.WriteAllText(changed.PackageImportFiles[1], "<Project><PropertyGroup><IsTestProject>true</IsTestProject></PropertyGroup></Project>");

            var found = Assert.Single(imports.FindChanged());

            Assert.Equal(changed.Project.Path, found.Path);
        }
    }

    private static ProjectUnit UnitIn(string folder, string name)
    {
        var obj = Path.Combine(folder, name, "obj");

        Directory.CreateDirectory(obj);

        return new ProjectUnit
        {
            Project = new ProjectFile(ToolchainPaths.Combine(folder, name + "/" + name + ".csproj"), name),
            Framework = "net11.0",
            PackageImportFiles = new List<string>
            {
                Path.Combine(obj, name + ".csproj.nuget.g.props"),
                Path.Combine(obj, name + ".csproj.nuget.g.targets")
            }
        };
    }
}