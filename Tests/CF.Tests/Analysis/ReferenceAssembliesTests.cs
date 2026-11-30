using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks how the reference assemblies of the installed .NET are found.
/// </summary>
public sealed class ReferenceAssembliesTests
{
    /// <summary>
    /// Versions are compared as numbers, so 11.0.0 is newer than 9.0.23 and 10.0.15, and a pre-release of a version is
    /// older than the version itself.
    /// </summary>
    [Fact]
    public void TheNewestVersionIsChosenByNumber()
    {
        var root = Path.Combine(TestPaths.Temp, "cf-dotnet-" + Guid.NewGuid().ToString("N"));

        try
        {
            AddPack(root, "9.0.23", "net9.0");
            AddPack(root, "10.0.15", "net10.0");
            AddPack(root, "11.0.0-preview.1", "net11.0");
            AddPack(root, "11.0.0", "net11.0");

            var found = new List<string>(ReferenceAssemblies.In(root));

            Assert.Single(found);
            Assert.Equal(Path.Combine(root, "packs", "Microsoft.NETCore.App.Ref", "11.0.0", "ref", "net11.0", "System.Runtime.dll"), found[0]);
            Assert.Empty(ReferenceAssemblies.In(Path.Combine(root, "nothing-here")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void AddPack(string root, string version, string framework)
    {
        var folder = Path.Combine(root, "packs", "Microsoft.NETCore.App.Ref", version, "ref", framework);

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "System.Runtime.dll"), string.Empty);
    }
}