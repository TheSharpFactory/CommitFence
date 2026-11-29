using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml.Linq;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// Writes the files of a small tree into a folder, from paths relative to it.
/// </summary>
internal static class TreeFiles
{
    public static string SourceText { get; } = "namespace N;\n\npublic class C\n{\n}\n";

    public static string NoRules { get; } = /*lang=json,strict*/ "{ \"rules\": [] }\n";

    public static string BracedIfRule { get; } = /*lang=json,strict*/ """
        {
            "rules": [
                {
                    "id": "TEAM010",
                    "language": "csharp",
                    "for": "if-statement",
                    "severity": "block",
                    "title": "No braces around a single-line if",
                    "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true },
                    "require": { "braces": false }
                }
            ]
        }

        """;

    public static void Write(string folder, string relativePath, string text)
    {
        var path = Path.Combine(folder, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }

    /// <summary>
    /// Writes a project file with the inputs the fake build reports, a plain source file for each source it compiles
    /// unless the tree holds one already, and the settings file.
    /// </summary>
    public static void WriteTree(string folder, IEnumerable<FakeProject> projects, string settings)
    {
        foreach(var project in projects)
        {
            WriteProject(folder, project);
            foreach(var source in SourcesOf(project))
            {
                if(!File.Exists(Path.Combine(folder, source)))
                    Write(folder, source, SourceText);
            }
        }

        Write(folder, "commitfence.json", settings);
    }

    public static List<string> ProjectReferences(IEnumerable<string> names)
    {
        var references = new List<string>();

        foreach(var name in names)
        {
            references.Add(name + "/" + name + ".csproj");
        }

        return references;
    }

    private static IEnumerable<string> SourcesOf(FakeProject project)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach(var unit in project.Units)
        {
            foreach(var source in unit.Compiles)
            {
                if(seen.Add(source))
                    yield return source;
            }
        }
    }

    private static IEnumerable<string> ReferencesOf(FakeProject project)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach(var unit in project.Units)
        {
            foreach(var reference in unit.References)
            {
                if(seen.Add(reference))
                    yield return reference;
            }
        }
    }

    private static void WriteProject(string folder, FakeProject project)
    {
        var projectFolder = Path.GetDirectoryName(Path.Combine(folder, project.Path));
        var items = new XElement("ItemGroup");

        foreach(var reference in ReferencesOf(project))
        {
            items.Add(new XElement("ProjectReference", new XAttribute("Include", Path.GetRelativePath(projectFolder, Path.Combine(folder, reference)))));
        }

        foreach(var source in SourcesOf(project))
        {
            items.Add(new XElement("Compile", new XAttribute("Include", Path.GetRelativePath(projectFolder, Path.Combine(folder, source)))));
        }

        var document = new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), items);

        Write(folder, project.Path, document.ToString());
    }
}