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

    /// <summary>
    /// A <c>dotnet</c> on the PATH that is a symbolic link is followed to its target: the packs lie beside the target, not
    /// beside the link.
    /// </summary>
    [Fact]
    public void ADotnetThatIsALinkIsFollowedToItsTarget()
    {
        var root = Path.Combine(TestPaths.Temp, "cf-dotnet-" + Guid.NewGuid().ToString("N"));
        var program = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";

        try
        {
            var real = Path.Combine(root, "real");
            var links = Path.Combine(root, "links");

            AddPack(real, "11.0.0", "net11.0");
            Directory.CreateDirectory(links);
            File.WriteAllText(Path.Combine(real, program), string.Empty);

            if(!TryLink(Path.Combine(links, program), Path.Combine(real, program)))
                Assert.Skip("this machine does not let a program make a symbolic link");

            Assert.Equal(real, ReferenceAssemblies.FolderOfDotnetOn(links));
            Assert.Null(ReferenceAssemblies.FolderOfDotnetOn(Path.Combine(root, "nothing-here")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static bool TryLink(string link, string target)
    {
        try
        {
            File.CreateSymbolicLink(link, target);

            return true;
        }
        catch(UnauthorizedAccessException)
        {
            return false;
        }
        catch(IOException)
        {
            return false;
        }
    }

    private static void AddPack(string root, string version, string framework)
    {
        var folder = Path.Combine(root, "packs", "Microsoft.NETCore.App.Ref", version, "ref", framework);

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "System.Runtime.dll"), string.Empty);
    }
}