using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Findings;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks that the walk of a folder does not go into a folder that is a link, nor read a file that is one: a link leads
/// wherever its target is.
/// </summary>
public sealed class LinkedFolderTests
{
    private static string NoClass { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "NC", "language": "csharp", "for": "class", "severity": "block", "title": "Every class breaks this", "require": { "name": "Nothing" } } ] }
        """;

    /// <summary>
    /// A folder below the folder under review that is a link to a folder outside it is not read, a plain folder beside it is
    /// read, and the folder given is read even when it is itself a link.
    /// </summary>
    [Fact]
    public void ALinkedFolderIsNotEnteredAndAPlainOneBesideItIs()
    {
        using(var folder = new TestFolder())
        {
            var under = Path.Combine(folder.Path, "Under");
            var outside = Path.Combine(folder.Path, "Outside");
            var link = Path.Combine(under, "Linked");

            Write(Path.Combine(under, "Real", "A.cs"), ClassNamed("A"));
            Write(Path.Combine(outside, "B.cs"), ClassNamed("B"));

            if(!TestLink.TryFolderLink(link, outside))
                Assert.Skip("this machine does not let a program make a link to a folder");

            try
            {
                var rules = RulesFixture.Parse(NoClass).ActiveRules;

                Assert.Equal(new string[] { "A.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(under, rules).Findings));
                Assert.Equal(new string[] { "B.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(link, rules).Findings));
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// A file in the folder under review that is a symbolic link to a file outside it is not read; a plain file beside it is.
    /// </summary>
    [Fact]
    public void AFileThatIsALinkIsNotRead()
    {
        using(var folder = new TestFolder())
        {
            var under = Path.Combine(folder.Path, "Under");
            var outsideFile = Path.Combine(folder.Path, "Outside", "B.cs");
            var link = Path.Combine(under, "B.cs");

            Write(Path.Combine(under, "A.cs"), ClassNamed("A"));
            Write(outsideFile, ClassNamed("B"));

            if(!TestLink.TryToFile(link, outsideFile))
                Assert.Skip("this machine does not let a program make a symbolic link");

            try
            {
                var rules = RulesFixture.Parse(NoClass).ActiveRules;

                Assert.Equal(new string[] { "A.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(under, rules).Findings));
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    private static List<string> FileNames(IReadOnlyList<Finding> findings)
    {
        var names = new List<string>();

        foreach(var finding in findings)
        {
            names.Add(Path.GetFileName(finding.File));
        }

        return names;
    }

    private static string ClassNamed(string name)
    {
        return "namespace Sample;\n\npublic class " + name + "\n{\n}\n";
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }
}