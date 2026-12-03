using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Tests.Analysis.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks the two entry points of the analysis that take rules: a fragment of code and a folder.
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
    /// A fragment gives findings with no path, and the property DateTime.Now is found at each spelling and not at another Now.
    /// </summary>
    [Fact]
    public void AFragmentFindsThePropertyAtEachSpellingAndNotAtAnotherNow()
    {
        var found = CodeAnalyzer.AnalyzeFragment(Sample, ProductRules.Only("TEAM012"));

        Assert.Equal(new string[] { "TEAM012 12:30", "TEAM012 13:28" }, Places(found));

        foreach(var finding in found)
        {
            Assert.Null(finding.File);
        }
    }

    /// <summary>
    /// A folder gives the findings of its files in ordinal order of the paths as one unit, and leaves out what is under bin and obj.
    /// </summary>
    [Fact]
    public void AFolderIsOneUnitWithoutItsBuildFolders()
    {
        var folder = Path.Combine(TestPaths.Temp, "cf-folder-" + Guid.NewGuid().ToString("N"));

        try
        {
            WriteFile(folder, "Use.cs", "namespace Sample;\n\npublic class User\n{\n    public object Read()\n    {\n        return System.DateTime.Now;\n    }\n}\n");
            WriteFile(folder, "Helper.cs", "namespace Sample;\n\npublic static class Helper\n{\n    public static object Value = System.DateTime.Now;\n}\n");
            WriteFile(folder, "obj/Generated.cs", "namespace Sample;\n\npublic class FromObj\n{\n    public object Value = System.DateTime.Now;\n}\n");
            WriteFile(folder, "bin/Built.cs", "namespace Sample;\n\npublic class FromBin\n{\n    public object Value = System.DateTime.Now;\n}\n");

            var found = CodeAnalyzer.AnalyzeFolder(folder, ProductRules.Only("TEAM012")).Findings;

            Assert.Equal(2, found.Count);
            Assert.Equal(Path.Combine(Path.GetFullPath(folder), "Helper.cs"), found[0].File);
            Assert.Equal(Path.Combine(Path.GetFullPath(folder), "Use.cs"), found[1].File);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    /// A name that cannot be resolved gives no exception and no finding that is not true.
    /// </summary>
    [Fact]
    public void AnUnresolvedNameIsSkipped()
    {
        var code = "public class Stamp\n{\n    public void Run()\n    {\n        var now = Missing.Thing.Now;\n    }\n}\n";

        Assert.Empty(CodeAnalyzer.AnalyzeFragment(code, ProductRules.Only("TEAM012")));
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
            CodeAnalyzer.AnalyzeFolder(folder, new List<RuleDefinition>());
        }
        catch(DirectoryNotFoundException refused)
        {
            return refused.Message;
        }

        return "AnalyzeFolder did not refuse the folder";
    }

    private static List<string> Places(IReadOnlyList<Finding> findings)
    {
        var places = new List<string>();

        foreach(var finding in findings)
        {
            places.Add(finding.RuleId + " " + finding.Line.Value + ":" + finding.Column.Value);
        }

        places.Sort(StringComparer.Ordinal);

        return places;
    }

    private static void WriteFile(string folder, string relative, string text)
    {
        var path = Path.Combine(folder, relative);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }
}