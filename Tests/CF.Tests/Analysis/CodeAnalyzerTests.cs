using System;
using System.IO;
using CF.Analysis;
using CF.Tests.Analysis.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks the two entry points of the analysis: a fragment of code and a folder.
/// </summary>
public sealed class CodeAnalyzerTests
{
    private static string Sample { get; } = """
        using System;
        using Clock = System.DateTime;

        namespace Sample;

        public class Stamp
        {
            public int Now { get; set; }

            public void Run()
            {
                var first = DateTime.Now;
                var second = Clock.Now;
                var third = Now;
            }
        }
        """;

    /// <summary>
    /// A fragment gives one file with no path, and the property DateTime.Now is found at each spelling and not at another Now.
    /// </summary>
    [Fact]
    public void AFragmentGivesTheFactsOfItsCode()
    {
        var result = CodeAnalyzer.AnalyzeFragment(Sample);

        Assert.Single(result.Files);
        Assert.Null(result.Files[0].Path);
        Assert.Equal("12:30,13:28", FactPlaces.PlacesOfUse(result.Files[0].Facts, "System.DateTime.Now"));
        Assert.Equal("14:21", FactPlaces.PlacesOfUse(result.Files[0].Facts, "Sample.Stamp.Now"));
    }

    /// <summary>
    /// A folder gives its files in ordinal order of the paths as one unit, and leaves out what is under bin and obj.
    /// </summary>
    [Fact]
    public void AFolderIsOneUnitWithoutItsBuildFolders()
    {
        var folder = Path.Combine(TestPaths.Temp, "cf-folder-" + Guid.NewGuid().ToString("N"));

        try
        {
            WriteFile(folder, "Helper.cs", "namespace Sample;\n\npublic static class Helper\n{\n    public static int Value;\n}\n");
            WriteFile(folder, "Use.cs", "namespace Sample;\n\npublic class User\n{\n    public int Read()\n    {\n        return Helper.Value;\n    }\n}\n");
            WriteFile(folder, "obj/Generated.cs", "namespace Sample;\n\npublic class FromObj\n{\n}\n");
            WriteFile(folder, "bin/Built.cs", "namespace Sample;\n\npublic class FromBin\n{\n}\n");

            var result = CodeAnalyzer.AnalyzeFolder(folder);

            Assert.Equal(2, result.Files.Count);
            Assert.Equal(Path.Combine(Path.GetFullPath(folder), "Helper.cs"), result.Files[0].Path);
            Assert.Equal(Path.Combine(Path.GetFullPath(folder), "Use.cs"), result.Files[1].Path);
            Assert.Equal("7:23", FactPlaces.PlacesOfUse(result.Files[1].Facts, "Sample.Helper.Value"));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    /// A name that cannot be resolved gives no exception and no fact that is not true.
    /// </summary>
    [Fact]
    public void AnUnresolvedNameIsSkipped()
    {
        var code = "public class Stamp\n{\n    public void Run()\n    {\n        var now = Missing.Thing.Now;\n    }\n}\n";

        var result = CodeAnalyzer.AnalyzeFragment(code);

        Assert.Single(result.Files);
        Assert.Equal(string.Empty, FactPlaces.PlacesOfUse(result.Files[0].Facts, "System.DateTime.Now"));
    }

    /// <summary>
    /// A folder that does not exist is refused by name.
    /// </summary>
    [Fact]
    public void AFolderThatDoesNotExistIsRefused()
    {
        var folder = Path.Combine(TestPaths.Temp, "cf-missing-" + Guid.NewGuid().ToString("N"));

        Assert.Contains("cf-missing-", RefusalOf(folder), StringComparison.Ordinal);
    }

    private static string RefusalOf(string folder)
    {
        try
        {
            CodeAnalyzer.AnalyzeFolder(folder);
        }
        catch(DirectoryNotFoundException refused)
        {
            return refused.Message;
        }

        return "AnalyzeFolder did not refuse the folder";
    }

    private static void WriteFile(string folder, string relative, string text)
    {
        var path = Path.Combine(folder, relative);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }
}